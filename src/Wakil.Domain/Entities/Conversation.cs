namespace Wakil.Domain.Entities;

public class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public string? CustomerName { get; set; }
    public Guid? PendingSlotId { get; set; }
    public bool OfferedSlots { get; set; }
    public bool PreferArabic { get; set; }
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
