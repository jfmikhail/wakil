using MediatR;
using Wakil.Application.Common;
using Wakil.Application.Common.Interfaces;
using Wakil.Domain.Entities;

namespace Wakil.Application.Features.Auth;

public record RegisterCommand(string BusinessName, string Type, string Email, string Password)
    : IRequest<RegisterResult>;

public record RegisterResult(bool Success, string? Error, Guid TenantId, string Slug);

public class RegisterHandler : IRequestHandler<RegisterCommand, RegisterResult>
{
    private readonly ITenantRepository _tenants;
    private readonly IUnitOfWork _uow;
    private readonly IPasswordHasher _hasher;

    public RegisterHandler(ITenantRepository tenants, IUnitOfWork uow, IPasswordHasher hasher)
    {
        _tenants = tenants;
        _uow = uow;
        _hasher = hasher;
    }

    public async Task<RegisterResult> Handle(RegisterCommand cmd, CancellationToken ct)
    {
        var email = cmd.Email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(cmd.BusinessName))
            return new(false, "Business name is required", Guid.Empty, "");
        if (!email.Contains('@'))
            return new(false, "Valid email is required", Guid.Empty, "");
        if (!PasswordRules.IsValid(cmd.Password))
            return new(false, "Password must be at least 6 characters", Guid.Empty, "");
        if (await _tenants.ByEmail(email, ct) is not null)
            return new(false, "This email is already registered", Guid.Empty, "");

        var type = cmd.Type.ToLowerInvariant() switch
        {
            "clinic" => BusinessType.Clinic,
            "restaurant" => BusinessType.Restaurant,
            "store" => BusinessType.Store,
            _ => BusinessType.Other
        };

        var slug = Slugger.FromName(cmd.BusinessName);
        if (await _tenants.SlugExists(slug, ct))
            slug += "-" + Guid.NewGuid().ToString("N")[..4];

        var tenant = new Tenant
        {
            Name = cmd.BusinessName.Trim(),
            Slug = slug,
            Type = type,
            Email = email,
            PasswordHash = _hasher.Hash(cmd.Password)
        };
        _tenants.Add(tenant);
        await _uow.SaveChangesAsync(ct);
        return new(true, null, tenant.Id, slug);
    }
}

public record LoginQuery(string Email, string Password) : IRequest<Tenant?>;

public class LoginHandler : IRequestHandler<LoginQuery, Tenant?>
{
    private readonly ITenantRepository _tenants;
    private readonly IPasswordHasher _hasher;

    public LoginHandler(ITenantRepository tenants, IPasswordHasher hasher)
    {
        _tenants = tenants;
        _hasher = hasher;
    }

    public async Task<Tenant?> Handle(LoginQuery q, CancellationToken ct)
    {
        var email = q.Email.Trim().ToLowerInvariant();
        var tenant = await _tenants.ByEmail(email, ct);
        if (tenant is null || !_hasher.Verify(q.Password, tenant.PasswordHash))
            return null;
        return tenant;
    }
}
