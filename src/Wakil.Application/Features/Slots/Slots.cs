using MediatR;
using Wakil.Application.Common.Interfaces;
using Wakil.Domain.Entities;

namespace Wakil.Application.Features.Slots;

public record AddSlotCommand(Guid TenantId, DateTime StartsAt, string Label, string? LabelEn = null, string? LabelAr = null) : IRequest<SlotDto?>;

public record SlotDto(Guid Id, DateTime StartsAt, string Label, string? LabelEn, string? LabelAr, bool IsBooked);

public class AddSlotHandler : IRequestHandler<AddSlotCommand, SlotDto?>
{
    private readonly ISlotRepository _slots;
    private readonly IUnitOfWork _uow;

    public AddSlotHandler(ISlotRepository slots, IUnitOfWork uow)
    {
        _slots = slots;
        _uow = uow;
    }

    public async Task<SlotDto?> Handle(AddSlotCommand cmd, CancellationToken ct)
    {
        var label = cmd.Label.Trim();
        var slot = new Slot
        {
            TenantId = cmd.TenantId, StartsAt = cmd.StartsAt, Label = label,
            LabelEn = string.IsNullOrWhiteSpace(cmd.LabelEn) ? label : cmd.LabelEn!.Trim(),
            LabelAr = string.IsNullOrWhiteSpace(cmd.LabelAr) ? label : cmd.LabelAr!.Trim()
        };
        _slots.Add(slot);
        await _uow.SaveChangesAsync(ct);
        return new SlotDto(slot.Id, slot.StartsAt, slot.Label, slot.LabelEn, slot.LabelAr, slot.IsBooked);
    }
}

public record ListSlotsQuery(Guid TenantId) : IRequest<List<SlotDto>>;

public class ListSlotsHandler : IRequestHandler<ListSlotsQuery, List<SlotDto>>
{
    private readonly ISlotRepository _slots;
    public ListSlotsHandler(ISlotRepository slots) => _slots = slots;

    public async Task<List<SlotDto>> Handle(ListSlotsQuery q, CancellationToken ct)
        => (await _slots.List(q.TenantId, ct))
            .Select(s => new SlotDto(s.Id, s.StartsAt, s.Label, s.LabelEn, s.LabelAr, s.IsBooked))
            .ToList();
}

public record DeleteSlotCommand(Guid TenantId, Guid SlotId) : IRequest<DeleteSlotResult>;

public enum DeleteSlotResult { Deleted, NotFound, HasBookings }

public class DeleteSlotHandler : IRequestHandler<DeleteSlotCommand, DeleteSlotResult>
{
    private readonly ISlotRepository _slots;
    private readonly IBookingRepository _bookings;
    private readonly IUnitOfWork _uow;

    public DeleteSlotHandler(ISlotRepository slots, IBookingRepository bookings, IUnitOfWork uow)
    {
        _slots = slots;
        _bookings = bookings;
        _uow = uow;
    }

    public async Task<DeleteSlotResult> Handle(DeleteSlotCommand cmd, CancellationToken ct)
    {
        var slot = await _slots.ById(cmd.TenantId, cmd.SlotId, ct);
        if (slot is null) return DeleteSlotResult.NotFound;
        // A slot someone booked keeps its real time and label: refuse instead of orphaning the booking.
        var booked = (await _bookings.List(cmd.TenantId, 500, ct)).Any(b => b.SlotId == slot.Id);
        if (booked) return DeleteSlotResult.HasBookings;
        _slots.Remove(slot);
        await _uow.SaveChangesAsync(ct);
        return DeleteSlotResult.Deleted;
    }
}
