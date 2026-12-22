namespace Wakil.Domain.Entities;

public enum BusinessType
{
    Clinic,
    Restaurant,
    Store,
    Other
}

public class Tenant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public BusinessType Type { get; set; } = BusinessType.Other;
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string? GeminiKey { get; set; }
    public string? WelcomeMessage { get; set; }

    // Last model failure (wrong key, quota, network) so the owner sees it in the dashboard
    // instead of a silent downgrade. Cleared on the next successful call.
    public string? GeminiLastError { get; set; }
    public DateTime? GeminiLastErrorAt { get; set; }

    // Where handoffs are announced: a WhatsApp number the owner sets.
    public string? NotificationWhatsAppNumber { get; set; }

    // WhatsApp channel (each business connects its own Kapso project / number).
    public string? WhatsAppPhoneNumberId { get; set; }
    public string? WhatsAppApiKey { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
