using MediatR;
using Wakil.Application.Common.Interfaces;
using Wakil.Domain.Entities;

namespace Wakil.Application.Features.Services;

public record ServiceDto(Guid Id, string NameEn, string NameAr, decimal PriceEgp, int SortOrder);

public record ListServicesQuery(Guid TenantId) : IRequest<List<ServiceDto>>;

public class ListServicesHandler : IRequestHandler<ListServicesQuery, List<ServiceDto>>
{
    private readonly IServiceRepository _services;
    public ListServicesHandler(IServiceRepository services) => _services = services;

    public async Task<List<ServiceDto>> Handle(ListServicesQuery q, CancellationToken ct) =>
        (await _services.List(q.TenantId, ct))
            .Select(s => new ServiceDto(s.Id, s.NameEn, s.NameAr, s.PriceEgp, s.SortOrder))
            .ToList();
}

public record AddServiceCommand(Guid TenantId, string NameEn, string NameAr, decimal PriceEgp)
    : IRequest<ServiceDto?>;

public class AddServiceHandler : IRequestHandler<AddServiceCommand, ServiceDto?>
{
    private readonly IServiceRepository _services;
    private readonly IUnitOfWork _uow;

    public AddServiceHandler(IServiceRepository services, IUnitOfWork uow)
    {
        _services = services;
        _uow = uow;
    }

    public async Task<ServiceDto?> Handle(AddServiceCommand cmd, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cmd.NameEn) && string.IsNullOrWhiteSpace(cmd.NameAr)) return null;
        if (cmd.PriceEgp <= 0) return null;
        var existing = await _services.List(cmd.TenantId, ct);
        var svc = new Service
        {
            TenantId = cmd.TenantId,
            NameEn = (cmd.NameEn ?? "").Trim(),
            NameAr = (cmd.NameAr ?? "").Trim(),
            PriceEgp = cmd.PriceEgp,
            SortOrder = existing.Count
        };
        _services.Add(svc);
        await _uow.SaveChangesAsync(ct);
        return new ServiceDto(svc.Id, svc.NameEn, svc.NameAr, svc.PriceEgp, svc.SortOrder);
    }
}

public record UpdateServiceCommand(Guid TenantId, Guid Id, string NameEn, string NameAr, decimal PriceEgp)
    : IRequest<ServiceDto?>;

public class UpdateServiceHandler : IRequestHandler<UpdateServiceCommand, ServiceDto?>
{
    private readonly IServiceRepository _services;
    private readonly IUnitOfWork _uow;

    public UpdateServiceHandler(IServiceRepository services, IUnitOfWork uow)
    {
        _services = services;
        _uow = uow;
    }

    public async Task<ServiceDto?> Handle(UpdateServiceCommand cmd, CancellationToken ct)
    {
        if (cmd.PriceEgp <= 0) return null;
        if (string.IsNullOrWhiteSpace(cmd.NameEn) && string.IsNullOrWhiteSpace(cmd.NameAr)) return null;
        var sv = await _services.ById(cmd.TenantId, cmd.Id, ct);
        if (sv is null) return null;
        sv.NameEn = (cmd.NameEn ?? "").Trim();
        sv.NameAr = (cmd.NameAr ?? "").Trim();
        sv.PriceEgp = cmd.PriceEgp;
        await _uow.SaveChangesAsync(ct);
        return new ServiceDto(sv.Id, sv.NameEn, sv.NameAr, sv.PriceEgp, sv.SortOrder);
    }
}

public record DeleteServiceCommand(Guid TenantId, Guid Id) : IRequest<bool>;

public class DeleteServiceHandler : IRequestHandler<DeleteServiceCommand, bool>
{
    private readonly IServiceRepository _services;
    private readonly IUnitOfWork _uow;

    public DeleteServiceHandler(IServiceRepository services, IUnitOfWork uow)
    {
        _services = services;
        _uow = uow;
    }

    public async Task<bool> Handle(DeleteServiceCommand cmd, CancellationToken ct)
    {
        var svc = await _services.ById(cmd.TenantId, cmd.Id, ct);
        if (svc is null) return false;
        _services.Remove(svc);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
