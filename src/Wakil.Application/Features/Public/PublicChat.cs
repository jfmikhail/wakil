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
    private readonly IUnitOfWork _uow;
    private readonly AgentConversation _agent;
    private readonly IHandoffNotifier _notifier;

    public SendCustomerMessageHandler(ITenantRepository tenants, IConversationRepository conversations,
        IUnitOfWork uow, AgentConversation agent, IHandoffNotifier notifier)
    {
        _tenants = tenants;
        _conversations = conversations;
        _uow = uow;
        _agent = agent;
        _notifier = notifier;
    }

    public async Task<ChatReply?> Handle(SendCustomerMessageCommand cmd, CancellationToken ct)
    {
        var tenant = await _tenants.BySlug(cmd.Slug, ct);
        if (tenant is null) return null;

        Conversation conv;
        if (cmd.ConversationId is { } cid &&
            await _conversations.ById(tenant.Id, cid, ct) is { } existing)
        {
            conv = existing;
        }
        else
        {
            conv = new Conversation { TenantId = tenant.Id, Channel = "web" };
            _conversations.Add(conv);
        }

        _conversations.AddMessage(new Message { ConversationId = conv.Id, FromCustomer = true, Text = cmd.Text });

        var reply = await _agent.ReplyAsync(tenant, conv, cmd.Text, ct);

        _conversations.AddMessage(new Message { ConversationId = conv.Id, FromCustomer = false, Text = reply });
        await _uow.SaveChangesAsync(ct);

        // The customer already has the handoff sentence; tell the business after, never before.
        if (conv.NeedsAnswer && conv.HandedOffQuestion == cmd.Text.Trim())
            await _notifier.NotifyAsync(tenant, conv, conv.HandedOffQuestion!, ct);

        return new ChatReply(conv.Id, reply);
    }
}
