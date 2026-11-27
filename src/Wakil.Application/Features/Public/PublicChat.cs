using MediatR;
using Wakil.Application.Common.Interfaces;
using Wakil.Application.Services;
using Wakil.Domain.Entities;

namespace Wakil.Application.Features.Public;

public record PublicBusinessDto(string Name, string Slug, string Type, string? WelcomeMessage);

public record GetPublicBusinessQuery(string Slug) : IRequest<PublicBusinessDto?>;

public class GetPublicBusinessHandler : IRequestHandler<GetPublicBusinessQuery, PublicBusinessDto?>
{
    private readonly ITenantRepository _tenants;
    public GetPublicBusinessHandler(ITenantRepository tenants) => _tenants = tenants;

    public async Task<PublicBusinessDto?> Handle(GetPublicBusinessQuery q, CancellationToken ct)
    {
        var t = await _tenants.BySlug(q.Slug, ct);
        return t is null ? null
            : new PublicBusinessDto(t.Name, t.Slug, t.Type.ToString().ToLower(), t.WelcomeMessage);
    }
}

public record PublicSlotDto(Guid Id, string Label, DateTime StartsAt);

public record GetPublicSlotsQuery(string Slug) : IRequest<List<PublicSlotDto>>;

public class GetPublicSlotsHandler : IRequestHandler<GetPublicSlotsQuery, List<PublicSlotDto>>
{
    private readonly ITenantRepository _tenants;
    private readonly ISlotRepository _slots;

    public GetPublicSlotsHandler(ITenantRepository tenants, ISlotRepository slots)
    {
        _tenants = tenants;
        _slots = slots;
    }

    public async Task<List<PublicSlotDto>> Handle(GetPublicSlotsQuery q, CancellationToken ct)
    {
        var tenant = await _tenants.BySlug(q.Slug, ct);
        if (tenant is null) return new();
        return (await _slots.FreeForTenant(tenant.Id, ct))
            .Select(s => new PublicSlotDto(s.Id, s.Label, s.StartsAt))
            .ToList();
    }
}

public record ChatReply(Guid ConversationId, string Reply);

public record SendCustomerMessageCommand(string Slug, Guid? ConversationId, string Text)
    : IRequest<ChatReply?>;

public class SendCustomerMessageHandler : IRequestHandler<SendCustomerMessageCommand, ChatReply?>
{
    private readonly ITenantRepository _tenants;
    private readonly IConversationRepository _conversations;
    private readonly ISlotRepository _slots;
    private readonly IDocumentRepository _documents;
    private readonly IBookingRepository _bookings;
    private readonly IUnitOfWork _uow;
    private readonly IGeminiClient _gemini;

    public SendCustomerMessageHandler(
        ITenantRepository tenants,
        IConversationRepository conversations,
        ISlotRepository slots,
        IDocumentRepository documents,
        IBookingRepository bookings,
        IUnitOfWork uow,
        IGeminiClient gemini)
    {
        _tenants = tenants;
        _conversations = conversations;
        _slots = slots;
        _documents = documents;
        _bookings = bookings;
        _uow = uow;
        _gemini = gemini;
    }

    public async Task<ChatReply?> Handle(SendCustomerMessageCommand cmd, CancellationToken ct)
    {
        var tenant = await _tenants.BySlug(cmd.Slug, ct);
        if (tenant is null) return null;

        var ar = cmd.Text.Any(c => c >= '\u0600' && c <= '\u06FF');

        Conversation conv;
        if (cmd.ConversationId is { } cid &&
            await _conversations.ById(tenant.Id, cid, ct) is { } existing)
        {
            conv = existing;
        }
        else
        {
            conv = new Conversation { TenantId = tenant.Id };
            _conversations.Add(conv);
        }

        _conversations.AddMessage(new Message { ConversationId = conv.Id, FromCustomer = true, Text = cmd.Text });

        var freeSlots = await _slots.FreeForTenant(tenant.Id, ct);

        string reply;
        var text = cmd.Text.Trim();
        if (ar) conv.PreferArabic = true;
        var useAr = ar || conv.PreferArabic;

        // 1. Awaiting a name to finish a booking?
        if (conv.PendingSlotId is { } psid)
        {
            var slot = freeSlots.FirstOrDefault(s => s.Id == psid);
            var name = text.Length > 60 ? text[..60] : text;
            if (slot is null)
            {
                conv.PendingSlotId = null;
                reply = AgentBrain.SlotTakenReply(useAr);
            }
            else
            {
                slot.IsBooked = true;
                conv.PendingSlotId = null;
                conv.CustomerName = name;
                _bookings.Add(new Booking
                {
                    TenantId = tenant.Id, SlotId = slot.Id,
                    CustomerName = name, ConversationId = conv.Id
                });
                reply = AgentBrain.BookingConfirmedReply(tenant, slot, name, useAr);
            }
        }
        // 2. Did the customer pick a slot number after being shown the list?
        else if (conv.OfferedSlots && freeSlots.Count > 0
                 && AgentBrain.ExtractPick(text, freeSlots.Count) is { } pick)
        {
            var slot = freeSlots[pick - 1];
            conv.OfferedSlots = false;
            if (string.IsNullOrWhiteSpace(conv.CustomerName))
            {
                conv.PendingSlotId = slot.Id;
                reply = AgentBrain.AskNameReply(useAr);
            }
            else
            {
                slot.IsBooked = true;
                _bookings.Add(new Booking
                {
                    TenantId = tenant.Id, SlotId = slot.Id,
                    CustomerName = conv.CustomerName!, ConversationId = conv.Id
                });
                reply = AgentBrain.BookingConfirmedReply(tenant, slot, conv.CustomerName!, useAr);
            }
        }
        // 3. Wants to see slots / book?
        else if (AgentBrain.WantsSlots(text))
        {
            conv.OfferedSlots = freeSlots.Count > 0;
            reply = AgentBrain.ListSlotsReply(tenant, freeSlots, useAr);
        }
        // 4. Greeting
        else if (AgentBrain.IsGreeting(text))
        {
            reply = AgentBrain.GreetingReply(tenant, useAr);
        }
        // 5. Knowledge question: retrieval over the tenant's chunks (+ optional Gemini phrasing)
        else
        {
            var chunks = await _documents.ChunksForTenant(tenant.Id, ct);
            var hits = Retrieval.Search(text, chunks);
            if (hits.Count == 0)
            {
                reply = AgentBrain.FallbackReply(useAr);
            }
            else if (!string.IsNullOrWhiteSpace(tenant.GeminiKey))
            {
                var context = string.Join("\n---\n", hits.Select(h => h.chunk.Text));
                var system = $"""
                    You are the customer-service assistant of {tenant.Name}.
                    Answer ONLY from the context below, in the customer's language (Egyptian Arabic is fine).
                    Be brief and helpful. If the answer is not in the context, say you will pass it to the team.
                    Context:
                    {context}
                    """;
                reply = await _gemini.GenerateAsync(tenant.GeminiKey!, system, text, ct)
                        ?? Retrieval.ComposeAnswer(hits);
            }
            else
            {
                reply = Retrieval.ComposeAnswer(hits);
            }
        }

        _conversations.AddMessage(new Message { ConversationId = conv.Id, FromCustomer = false, Text = reply });
        await _uow.SaveChangesAsync(ct);
        return new ChatReply(conv.Id, reply);
    }
}
