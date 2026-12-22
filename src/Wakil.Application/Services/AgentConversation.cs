using Microsoft.Extensions.Logging;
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
    private readonly ILogger<AgentConversation> _log;

    public AgentConversation(ISlotRepository slots, IDocumentRepository documents,
        IBookingRepository bookings, IGeminiClient gemini, IAgentOptions options,
        IServiceRepository services, ILogger<AgentConversation> log)
    {
        _services = services;
        _slots = slots;
        _documents = documents;
        _bookings = bookings;
        _gemini = gemini;
        _options = options;
        _log = log;
    }

    public async Task<string> ReplyAsync(Tenant tenant, Conversation conv, string text, CancellationToken ct)
    {
        // Answer in the language the customer is writing now, and follow them when they switch.
        // Messages with no letters (a slot number, digits) keep the previous language.
        var ar = text.Any(c => c >= '\u0600' && c <= '\u06FF');
        var hasLetters = text.Any(char.IsLetter);
        if (hasLetters && !conv.LanguageSet)
        {
            conv.PreferArabic = ar;
            conv.LanguageSet = true;
        }
        var useAr = conv.PreferArabic;

        var freeSlots = await _slots.FreeForTenant(tenant.Id, ct);
        var trimmed = text.Trim();

        // A phone number the customer sends us is kept on the conversation, so the clinic
        // can call back when the agent had to hand the question over.
        if (AgentBrain.LooksLikePhone(trimmed) && string.IsNullOrWhiteSpace(conv.CustomerPhone))
        {
            conv.CustomerPhone = new string(trimmed.Where(char.IsDigit).ToArray());
            if (conv.PendingSlotId is null)
                return AgentBrain.PhoneSavedReply(useAr);
        }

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

        // 2. Did the customer pick a slot number from the list we just showed?
        // The pick resolves against that list, not against every free slot: after the
        // service and day steps the numbers mean what the customer was looking at.
        if (conv.BookingStage == "slot" && !string.IsNullOrWhiteSpace(conv.OfferedSlotIds)
            && AgentBrain.ExtractPick(trimmed, conv.OfferedSlotIds!.Split(',').Length) is { } pick)
        {
            var ids = conv.OfferedSlotIds!.Split(',').Select(x => Guid.Parse(x)).ToList();
            var slot = freeSlots.FirstOrDefault(s => s.Id == ids[pick - 1]);
            conv.OfferedSlotIds = null;
            conv.BookingStage = null;
            if (slot is null)
                return AgentBrain.SlotTakenReply(useAr);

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

        // 3. Wants to see slots / book? Hours and cancellation questions are policy questions:
        // "مواعيد العمل" and "can I cancel my appointment" must reach the documents, not the slot list.
        if (AgentBrain.WantsSlots(trimmed) && !AgentBrain.WantsPolicyOrHours(trimmed))
        {
            var bookable = (await _services.List(tenant.Id, ct)).Where(s => s.PriceEgp > 0).ToList();
            if (bookable.Count == 0)
            {
                // No catalog to choose from: fall back to the flat list.
                var shown = freeSlots.OrderBy(s => s.StartsAt).ToList();
                conv.BookingStage = shown.Count > 0 ? "slot" : null;
                conv.OfferedSlotIds = shown.Count > 0 ? string.Join(",", shown.Select(s => s.Id)) : null;
                return AgentBrain.ListSlotsReply(tenant, shown, useAr);
            }

            // Step 1: the service. If they already named one, skip straight to the day.
            if (AgentBrain.MatchService(trimmed, bookable) is { } named)
            {
                conv.PendingServiceId = named.Id;
                conv.BookingStage = "day";
                return AgentBrain.DayChoiceReply(useAr);
            }
            conv.PendingServiceId = null;
            conv.OfferedSlotIds = null;
            conv.BookingStage = "service";
            return AgentBrain.ServiceChoiceReply(bookable, useAr);
        }

        // Step 1 -> step 2: the service number, then the day.
        if (conv.BookingStage == "service")
        {
            var bookable = (await _services.List(tenant.Id, ct)).Where(s => s.PriceEgp > 0).ToList();
            var picked = AgentBrain.ExtractPick(trimmed, bookable.Count) is { } sp ? bookable[sp - 1]
                       : AgentBrain.MatchService(trimmed, bookable);
            if (picked is null) return AgentBrain.ServiceChoiceReply(bookable, useAr);
            conv.PendingServiceId = picked.Id;
            conv.BookingStage = "day";
            return AgentBrain.DayChoiceReply(useAr);
        }

        // Step 2 -> step 3: the day, then that service's slots on it.
        if (conv.BookingStage == "day" && conv.PendingServiceId is { } svcId)
        {
            var bookable = await _services.List(tenant.Id, ct);
            var svc = bookable.FirstOrDefault(s => s.Id == svcId);
            if (svc is null)
            {
                conv.BookingStage = null;
                conv.PendingServiceId = null;
                return AgentBrain.ServiceChoiceReply(bookable.Where(s => s.PriceEgp > 0).ToList(), useAr);
            }

            var today = AgentBrain.ClinicToday();
            // "3" is the "another day" option, not a date: ask which date.
            DateTime? day = AgentBrain.ExtractPick(trimmed, 3) switch
            {
                1 => today,
                2 => today.AddDays(1),
                3 => null,
                _ => AgentBrain.ParseDay(trimmed)
            };
            if (day is null) return AgentBrain.DayChoiceReply(useAr);

            var wanted = day.Value.Date;
            var onDay = AgentBrain.SlotsForServiceOnDay(freeSlots, svc, wanted);
            DateTime? movedFrom = null;
            if (onDay.Count == 0)
            {
                // Nothing that day: offer the next day this service actually has an opening.
                var next = freeSlots
                    .Where(s => AgentBrain.SlotMatchesService(s, svc) && AgentBrain.SlotLocalDay(s) > wanted)
                    .OrderBy(s => s.StartsAt)
                    .Select(AgentBrain.SlotLocalDay)
                    .FirstOrDefault();
                if (next == default)
                {
                    // Stay on the day step: the customer may still try another date.
                    conv.BookingStage = "day";
                    conv.OfferedSlotIds = null;
                    return AgentBrain.NoSlotsForServiceReply(svc, wanted, useAr);
                }
                movedFrom = wanted;
                wanted = next;
                onDay = AgentBrain.SlotsForServiceOnDay(freeSlots, svc, wanted);
            }

            conv.BookingStage = "slot";
            conv.OfferedSlotIds = string.Join(",", onDay.Select(s => s.Id));
            return AgentBrain.DaySlotsReply(svc, onDay, wanted, useAr, movedFrom);
        }

        // 4. Greeting
        if (AgentBrain.IsGreeting(trimmed))
            return AgentBrain.GreetingReply(tenant, useAr);

        // 5. Knowledge question: retrieval over the tenant's chunks (+ optional Gemini phrasing)
        var chunks = await _documents.ChunksForTenant(tenant.Id, ct);
        var hits = Retrieval.Search(trimmed, chunks);
        if (hits.Count == 0)
            return Handoff(conv, trimmed, useAr);

        _log.LogInformation("[agent] q=\"{Question}\" chunks={Chunks} hits={Hits} top={Top}",
            trimmed.Length > 120 ? trimmed[..120] : trimmed, chunks.Count, hits.Count,
            string.Join(", ", hits.Select(h => $"{h.chunk.DocumentId.ToString()[..8]}:{h.score}")));

        var key = string.IsNullOrWhiteSpace(tenant.GeminiKey) ? _options.DefaultGeminiKey : tenant.GeminiKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            // No model, no natural answer. Never send the customer a dumped document.
            tenant.GeminiLastError = "No Gemini key is set for this business";
            tenant.GeminiLastErrorAt = DateTime.UtcNow;
            return Handoff(conv, trimmed, useAr);
        }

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

        var result = await _gemini.GenerateAsync(key!, system, trimmed, ct);
        if (result.Ok)
        {
            if (tenant.GeminiLastError != null)
            {
                tenant.GeminiLastError = null;
                tenant.GeminiLastErrorAt = null;
            }
            if (AgentBrain.LooksLikeHandoff(result.Text!))
            {
                conv.NeedsAnswer = true;
                conv.HandedOffQuestion = trimmed.Length > 500 ? trimmed[..500] : trimmed;
                conv.HandedOffAt = DateTime.UtcNow;
            }
            return result.Text!;
        }

        // The model failed: record why (the owner sees it in Settings), log it, and answer
        // the customer with the handoff line instead of a wall of raw document text.
        tenant.GeminiLastError = result.Error ?? "Gemini call failed";
        tenant.GeminiLastErrorAt = DateTime.UtcNow;
        _log.LogWarning("[agent] model failed, handing off: {Error}", tenant.GeminiLastError);
        return Handoff(conv, trimmed, useAr);
    }

    // The agent could not answer: flag the conversation for the clinic and answer the
    // customer with the handoff line. Never the raw document text.
    private static string Handoff(Conversation conv, string question, bool ar)
    {
        conv.NeedsAnswer = true;
        conv.HandedOffQuestion = question.Length > 500 ? question[..500] : question;
        conv.HandedOffAt = DateTime.UtcNow;
        return AgentBrain.FallbackReply(ar);
    }
}
