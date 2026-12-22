using MediatR;
using Wakil.Application.Common.Interfaces;

namespace Wakil.Application.Features.Settings;

// Saving settings tests the key once, so a wrong key is rejected in the owner's face
// instead of silently breaking every answer afterwards.
public record UpdateSettingsResult(bool Saved, bool KeyChecked, bool KeyOk, string? Error);

public record UpdateSettingsCommand(Guid TenantId, string? GeminiKey, string? WelcomeMessage,
    string? NotificationWhatsAppNumber = null, bool ClearGeminiKey = false)
    : IRequest<UpdateSettingsResult>;

public class UpdateSettingsHandler : IRequestHandler<UpdateSettingsCommand, UpdateSettingsResult>
{
    private readonly ITenantRepository _tenants;
    private readonly IUnitOfWork _uow;
    private readonly IGeminiClient _gemini;

    public UpdateSettingsHandler(ITenantRepository tenants, IUnitOfWork uow, IGeminiClient gemini)
    {
        _tenants = tenants;
        _uow = uow;
        _gemini = gemini;
    }

    public async Task<UpdateSettingsResult> Handle(UpdateSettingsCommand cmd, CancellationToken ct)
    {
        var tenant = await _tenants.ById(cmd.TenantId, ct);
        if (tenant is null) return new UpdateSettingsResult(false, false, false, null);
        // An empty key field means "leave the stored key alone". The dashboard never prefills it,
        // so treating empty as a delete wiped a working key the moment someone saved any other field.
        // Removing the key is its own explicit action.
        string? newKey = null;
        var keyChanged = false;
        if (cmd.ClearGeminiKey)
        {
            keyChanged = tenant.GeminiKey != null;
            tenant.GeminiKey = null;
        }
        else if (!string.IsNullOrWhiteSpace(cmd.GeminiKey))
        {
            newKey = cmd.GeminiKey.Trim();
            keyChanged = newKey != tenant.GeminiKey;
            tenant.GeminiKey = newKey;
        }
        if (keyChanged)
        {
            // A new or removed key clears the last failure: the owner's change should clear the warning.
            tenant.GeminiLastError = null;
            tenant.GeminiLastErrorAt = null;
        }
        tenant.WelcomeMessage = string.IsNullOrWhiteSpace(cmd.WelcomeMessage) ? null : cmd.WelcomeMessage.Trim();
        tenant.NotificationWhatsAppNumber = string.IsNullOrWhiteSpace(cmd.NotificationWhatsAppNumber)
            ? null : cmd.NotificationWhatsAppNumber.Trim();

        var keyChecked = false;
        var keyOk = false;
        string? error = null;
        if (!string.IsNullOrWhiteSpace(newKey))
        {
            keyChecked = true;
            var probe = await _gemini.GenerateAsync(newKey!, "Reply with the single word OK.", "ping", ct);
            keyOk = probe.Ok;
            error = probe.Ok ? null : probe.Error;
            tenant.GeminiLastError = error;
            tenant.GeminiLastErrorAt = error is null ? null : DateTime.UtcNow;
        }

        await _uow.SaveChangesAsync(ct);
        return new UpdateSettingsResult(true, keyChecked, keyOk, error);
    }
}

public record TenantSettingsDto(string Name, string Slug, string Type, string Email,
    bool HasGeminiKey, string? WelcomeMessage, string? GeminiLastError, DateTime? GeminiLastErrorAt,
    string? NotificationWhatsAppNumber);

public record GetSettingsQuery(Guid TenantId) : IRequest<TenantSettingsDto?>;

public class GetSettingsHandler : IRequestHandler<GetSettingsQuery, TenantSettingsDto?>
{
    private readonly ITenantRepository _tenants;
    public GetSettingsHandler(ITenantRepository tenants) => _tenants = tenants;

    public async Task<TenantSettingsDto?> Handle(GetSettingsQuery q, CancellationToken ct)
    {
        var t = await _tenants.ById(q.TenantId, ct);
        return t is null ? null : new TenantSettingsDto(
            t.Name, t.Slug, t.Type.ToString().ToLower(), t.Email, t.GeminiKey != null, t.WelcomeMessage,
            t.GeminiLastError, t.GeminiLastErrorAt, t.NotificationWhatsAppNumber);
    }
}
