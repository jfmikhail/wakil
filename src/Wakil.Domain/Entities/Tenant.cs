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
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
