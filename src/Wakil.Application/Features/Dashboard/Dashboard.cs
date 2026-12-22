using MediatR;
using Wakil.Application.Common.Interfaces;

namespace Wakil.Application.Features.Dashboard;

public record ConversationDto(Guid Id, string? CustomerName, DateTime CreatedAt, string LastMessage,
    bool NeedsAnswer, string? HandedOffQuestion, string? CustomerPhone);

public record ListConversationsQuery(Guid TenantId) : IRequest<List<ConversationDto>>;

public class ListConversationsHandler : IRequestHandler<ListConversationsQuery, List<ConversationDto>>
{
    private readonly IConversationRepository _conversations;
    public ListConversationsHandler(IConversationRepository conversations) => _conversations = conversations;

    public async Task<List<ConversationDto>> Handle(ListConversationsQuery q, CancellationToken ct)
    {
        var convs = await _conversations.List(q.TenantId, 100, ct);
        var result = new List<ConversationDto>();
        foreach (var c in convs)
        {
            // The owner triages by what the customer asked, not by the agent's reply.
            var last = await _conversations.LastCustomerMessageText(c.Id, ct)
                       ?? await _conversations.LastMessageText(c.Id, ct);
            result.Add(new ConversationDto(c.Id, c.CustomerName, c.CreatedAt, last ?? "",
                c.NeedsAnswer, c.HandedOffQuestion, c.CustomerPhone));
        }
        return result;
    }
}

public record MessageDto(bool FromCustomer, string Text, DateTime Ts);

public record GetConversationQuery(Guid TenantId, Guid ConversationId) : IRequest<List<MessageDto>>;

public class GetConversationHandler : IRequestHandler<GetConversationQuery, List<MessageDto>>
{
    private readonly IConversationRepository _conversations;
    public GetConversationHandler(IConversationRepository conversations) => _conversations = conversations;

    public async Task<List<MessageDto>> Handle(GetConversationQuery q, CancellationToken ct)
    {
        var conv = await _conversations.ById(q.TenantId, q.ConversationId, ct);
        if (conv is null) return new();
        return (await _conversations.Messages(conv.Id, ct))
            .Select(m => new MessageDto(m.FromCustomer, m.Text, m.Ts))
            .ToList();
    }
}

public record DeleteConversationCommand(Guid TenantId, Guid ConversationId) : IRequest<bool>;

public class DeleteConversationHandler : IRequestHandler<DeleteConversationCommand, bool>
{
    private readonly IConversationRepository _conversations;
    private readonly IUnitOfWork _uow;

    public DeleteConversationHandler(IConversationRepository conversations, IUnitOfWork uow)
    {
        _conversations = conversations;
        _uow = uow;
    }

    public async Task<bool> Handle(DeleteConversationCommand cmd, CancellationToken ct)
    {
        var conv = await _conversations.ById(cmd.TenantId, cmd.ConversationId, ct);
        if (conv is null) return false;
        _conversations.RemoveMessagesFor(conv.Id);
        _conversations.Remove(conv);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}

public record BookingDto(Guid Id, string SlotLabel, DateTime StartsAt, string CustomerName, string? Phone, DateTime CreatedAt);

public record ListBookingsQuery(Guid TenantId) : IRequest<List<BookingDto>>;

public class ListBookingsHandler : IRequestHandler<ListBookingsQuery, List<BookingDto>>
{
    private readonly IBookingRepository _bookings;
    private readonly ISlotRepository _slots;
    private readonly IConversationRepository _conversations;

    public ListBookingsHandler(IBookingRepository bookings, ISlotRepository slots, IConversationRepository conversations)
    {
        _bookings = bookings;
        _slots = slots;
        _conversations = conversations;
    }

    public async Task<List<BookingDto>> Handle(ListBookingsQuery q, CancellationToken ct)
    {
        var bookings = await _bookings.List(q.TenantId, 200, ct);
        var slots = (await _slots.ByIds(bookings.Select(b => b.SlotId), ct))
            .ToDictionary(s => s.Id);
        var result = new List<BookingDto>();
        foreach (var b in bookings)
        {
            string? phone = null;
            if (b.ConversationId is { } cid && await _conversations.ById(q.TenantId, cid, ct) is { } conv)
                phone = conv.CustomerPhone;
            result.Add(new BookingDto(
                b.Id,
                slots.TryGetValue(b.SlotId, out var s) ? s.Label : "",
                slots.TryGetValue(b.SlotId, out var s2) ? s2.StartsAt : b.CreatedAt,
                b.CustomerName, phone, b.CreatedAt));
        }
        return result;
    }
}

public record DeleteBookingCommand(Guid TenantId, Guid BookingId) : IRequest<bool>;

// Cancelling a booking frees its slot again so someone else can take it.
public class DeleteBookingHandler : IRequestHandler<DeleteBookingCommand, bool>
{
    private readonly IBookingRepository _bookings;
    private readonly ISlotRepository _slots;
    private readonly IUnitOfWork _uow;

    public DeleteBookingHandler(IBookingRepository bookings, ISlotRepository slots, IUnitOfWork uow)
    {
        _bookings = bookings;
        _slots = slots;
        _uow = uow;
    }

    public async Task<bool> Handle(DeleteBookingCommand cmd, CancellationToken ct)
    {
        var booking = await _bookings.ById(cmd.TenantId, cmd.BookingId, ct);
        if (booking is null) return false;
        if (await _slots.ById(cmd.TenantId, booking.SlotId, ct) is { } slot)
            slot.IsBooked = false;
        _bookings.Remove(booking);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
