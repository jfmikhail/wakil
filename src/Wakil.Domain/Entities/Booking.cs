namespace Wakil.Domain.Entities;

public class Slot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public string Label { get; set; } = ""; // display label, e.g. "Sunday 5:00 PM"
    public DateTime StartsAt { get; set; }
    public bool IsBooked { get; set; }
}

public class Booking
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid SlotId { get; set; }
    public string CustomerName { get; set; } = "";
    public Guid? ConversationId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
