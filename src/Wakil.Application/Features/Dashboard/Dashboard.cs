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
            var last = await _conversations.LastMessageText(c.Id, ct);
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

public record BookingDto(Guid Id, string SlotLabel, DateTime StartsAt, string CustomerName, DateTime CreatedAt);

public record ListBookingsQuery(Guid TenantId) : IRequest<List<BookingDto>>;

public class ListBookingsHandler : IRequestHandler<ListBookingsQuery, List<BookingDto>>
{
    private readonly IBookingRepository _bookings;
    private readonly ISlotRepository _slots;

    public ListBookingsHandler(IBookingRepository bookings, ISlotRepository slots)
    {
        _bookings = bookings;
        _slots = slots;
    }

    public async Task<List<BookingDto>> Handle(ListBookingsQuery q, CancellationToken ct)
    {
        var bookings = await _bookings.List(q.TenantId, 200, ct);
        var slots = (await _slots.ByIds(bookings.Select(b => b.SlotId), ct))
            .ToDictionary(s => s.Id);
        return bookings.Select(b => new BookingDto(
            b.Id,
            slots.TryGetValue(b.SlotId, out var s) ? s.Label : "",
            slots.TryGetValue(b.SlotId, out var s2) ? s2.StartsAt : b.CreatedAt,
            b.CustomerName, b.CreatedAt)).ToList();
    }
}
