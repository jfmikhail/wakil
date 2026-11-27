using MediatR;
using Wakil.Application.Common.Interfaces;

namespace Wakil.Application.Features.Settings;

public record UpdateSettingsCommand(Guid TenantId, string? GeminiKey, string? WelcomeMessage)
    : IRequest<bool>;

public class UpdateSettingsHandler : IRequestHandler<UpdateSettingsCommand, bool>
{
    private readonly ITenantRepository _tenants;
    private readonly IUnitOfWork _uow;

    public UpdateSettingsHandler(ITenantRepository tenants, IUnitOfWork uow)
    {
        _tenants = tenants;
        _uow = uow;
    }

    public async Task<bool> Handle(UpdateSettingsCommand cmd, CancellationToken ct)
    {
        var tenant = await _tenants.ById(cmd.TenantId, ct);
        if (tenant is null) return false;
        tenant.GeminiKey = string.IsNullOrWhiteSpace(cmd.GeminiKey) ? null : cmd.GeminiKey.Trim();
        tenant.WelcomeMessage = string.IsNullOrWhiteSpace(cmd.WelcomeMessage) ? null : cmd.WelcomeMessage.Trim();
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}

public record TenantSettingsDto(string Name, string Slug, string Type, string Email,
    bool HasGeminiKey, string? WelcomeMessage);

public record GetSettingsQuery(Guid TenantId) : IRequest<TenantSettingsDto?>;

public class GetSettingsHandler : IRequestHandler<GetSettingsQuery, TenantSettingsDto?>
{
    private readonly ITenantRepository _tenants;
    public GetSettingsHandler(ITenantRepository tenants) => _tenants = tenants;

    public async Task<TenantSettingsDto?> Handle(GetSettingsQuery q, CancellationToken ct)
    {
        var t = await _tenants.ById(q.TenantId, ct);
        return t is null ? null : new TenantSettingsDto(
            t.Name, t.Slug, t.Type.ToString().ToLower(), t.Email, t.GeminiKey != null, t.WelcomeMessage);
    }
}
