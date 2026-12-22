namespace Wakil.Domain.Entities;

// Tiny key/value store for app-level settings that must survive restarts (VAPID keys).
public class AppKv
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}
