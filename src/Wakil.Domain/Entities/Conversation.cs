namespace Wakil.Domain.Entities;

public class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public string? CustomerName { get; set; }
    public Guid? PendingSlotId { get; set; }
    public bool OfferedSlots { get; set; }

    // Booking is two steps: the customer picks the service, then the day, then the time.
    // BookingStage is null | "service" | "day" | "slot".
    public string? BookingStage { get; set; }
    public Guid? PendingServiceId { get; set; }
    // The slots last shown, in the order they were numbered: the pick index resolves here.
    public string? OfferedSlotIds { get; set; }
    public bool PreferArabic { get; set; }
    // The language is fixed on the customer's first real message and then kept, so a
    // stray English word does not flip the whole thread.
    public bool LanguageSet { get; set; }

    // "web" for the public chat link, "whatsapp" for the WhatsApp channel.
    public string Channel { get; set; } = "web";
    // WhatsApp sender phone number (digits, no plus) when Channel == "whatsapp".
    public string? ExternalContact { get; set; }

    // The agent could not answer and passed the question to the team: the clinic must
    // see this conversation in the dashboard, with the question and a way to call back.
    public bool NeedsAnswer { get; set; }
    public string? HandedOffQuestion { get; set; }
    public DateTime? HandedOffAt { get; set; }
    public string? CustomerPhone { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Message
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public bool FromCustomer { get; set; }
    public string Text { get; set; } = "";
    public DateTime Ts { get; set; } = DateTime.UtcNow;
}
