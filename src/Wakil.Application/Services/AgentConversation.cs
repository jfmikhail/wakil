using Wakil.Application.Common.Interfaces;
using Wakil.Domain.Entities;

namespace Wakil.Application.Services;

// One turn of a customer conversation: intents (greeting, list slots, book, name capture)
// plus retrieval over the tenant's document chunks, with optional LLM phrasing.
// Shared by the web chat link and the WhatsApp channel so both behave identically.
public class AgentConversation
{
    private readonly ISlotRepository _slots;
    private readonly IDocumentRepository _documents;
    private readonly IBookingRepository _bookings;
    private readonly IGeminiClient _gemini;
    private readonly IAgentOptions _options;
    private readonly IServiceRepository _services;

    public AgentConversation(ISlotRepository slots, IDocumentRepository documents,
        IBookingRepository bookings, IGeminiClient gemini, IAgentOptions options,
        IServiceRepository services)
    {
        _services = services;
        _slots = slots;
        _documents = documents;
        _bookings = bookings;
        _gemini = gemini;
        _options = options;
    }

    public async Task<string> ReplyAsync(Tenant tenant, Conversation conv, string text, CancellationToken ct)
    {
        // Answer in the language the customer is writing now, and follow them when they switch.
        // Messages with no letters (a slot number, digits) keep the previous language.
        var ar = text.Any(c => c >= '\u0600' && c <= '\u06FF');
        var hasLetters = text.Any(char.IsLetter);
        if (hasLetters) conv.PreferArabic = ar;
        var useAr = conv.PreferArabic;

        var freeSlots = await _slots.FreeForTenant(tenant.Id, ct);
        var trimmed = text.Trim();

        // 1. Awaiting a name to finish a booking?
        if (conv.PendingSlotId is { } psid)
        {
            var slot = freeSlots.FirstOrDefault(s => s.Id == psid);
            var name = trimmed.Length > 60 ? trimmed[..60] : trimmed;
            if (slot is null)
            {
                conv.PendingSlotId = null;
                return AgentBrain.SlotTakenReply(useAr);
            }

            slot.IsBooked = true;
            conv.PendingSlotId = null;
            conv.CustomerName = name;
            _bookings.Add(new Booking
            {
                TenantId = tenant.Id, SlotId = slot.Id,
                CustomerName = name, ConversationId = conv.Id
            });
            return AgentBrain.BookingConfirmedReply(tenant, slot, name, useAr);
        }

        // 2. Did the customer pick a slot number after being shown the list?
        if (conv.OfferedSlots && freeSlots.Count > 0
            && AgentBrain.ExtractPick(trimmed, freeSlots.Count) is { } pick)
        {
            var slot = freeSlots[pick - 1];
            conv.OfferedSlots = false;
            if (string.IsNullOrWhiteSpace(conv.CustomerName))
            {
                conv.PendingSlotId = slot.Id;
                return AgentBrain.AskNameReply(useAr);
            }

            slot.IsBooked = true;
            _bookings.Add(new Booking
            {
                TenantId = tenant.Id, SlotId = slot.Id,
                CustomerName = conv.CustomerName!, ConversationId = conv.Id
            });
            return AgentBrain.BookingConfirmedReply(tenant, slot, conv.CustomerName!, useAr);
        }

        // 2b. Asking about an appointment already confirmed in this conversation?
        if (AgentBrain.AsksWhen(trimmed)
            && await _bookings.LatestForConversation(conv.Id, ct) is { } booking
            && await _slots.ById(tenant.Id, booking.SlotId, ct) is { } booked)
        {
            return AgentBrain.MyBookingReply(tenant, booked, booking.CustomerName, useAr);
        }

        // 2b2. Acknowledgement or closer: a short natural reply, never the handoff fallback.
        if (AgentBrain.IsAcknowledgement(trimmed))
        {
            var hasBooking = await _bookings.LatestForConversation(conv.Id, ct) is not null;
            return AgentBrain.AckReply(useAr, hasBooking);
        }

        // 2c. Price question: answered from the service catalog, never from document search,
        // so it is correct in Arabic and English however the customer phrases it.
        if (AgentBrain.WantsPrices(trimmed))
        {
            var catalog = await _services.List(tenant.Id, ct);
            if (AgentBrain.MatchService(trimmed, catalog) is { } one)
                return AgentBrain.ServicePriceReply(tenant, one, useAr);
            if (catalog.Count > 0)
                return AgentBrain.PricesListReply(tenant, catalog, useAr);
        }

        // 3. Wants to see slots / book?
        if (AgentBrain.WantsSlots(trimmed))
        {
            conv.OfferedSlots = freeSlots.Count > 0;
            return AgentBrain.ListSlotsReply(tenant, freeSlots, useAr);
        }

        // 4. Greeting
        if (AgentBrain.IsGreeting(trimmed))
            return AgentBrain.GreetingReply(tenant, useAr);

        // 5. Knowledge question: retrieval over the tenant's chunks (+ optional Gemini phrasing)
        var chunks = await _documents.ChunksForTenant(tenant.Id, ct);
        var hits = Retrieval.Search(trimmed, chunks);
        if (hits.Count == 0)
            return AgentBrain.FallbackReply(useAr);

        var key = string.IsNullOrWhiteSpace(tenant.GeminiKey) ? _options.DefaultGeminiKey : tenant.GeminiKey;
        if (!string.IsNullOrWhiteSpace(key))
        {
            var context = string.Join("\n---\n", hits.Select(h => h.chunk.Text));
            var language = useAr
                ? "Reply in Egyptian Arabic even though the context below is in English: translate it. " +
                  "Write prices naturally in Arabic, for example 2500 جنيه instead of 2500 EGP. " +
                  "Write doctor and service names the way an Egyptian clinic would say them."
                : "Reply in English. Write prices in EGP.";
            var system = $"""
                You are the customer-service assistant of {tenant.Name}.
                Answer ONLY from the context below. {language}
                Be brief and helpful. If the answer is not in the context, say you will pass it to the team.
                Context:
                {context}
                """;
            return await _gemini.GenerateAsync(key!, system, trimmed, ct)
                   ?? Retrieval.ComposeAnswer(hits);
        }

        return Retrieval.ComposeAnswer(hits);
    }
}
