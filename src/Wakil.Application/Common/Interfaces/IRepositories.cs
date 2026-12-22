using Wakil.Domain.Entities;

namespace Wakil.Application.Common.Interfaces;

// Thin repository interfaces (Application layer). Implementations live in Infrastructure.
// The DbContext doubles as the Unit of Work through IUnitOfWork.SaveChangesAsync.

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface ITenantRepository
{
    Task<Tenant?> ById(Guid id, CancellationToken ct = default);
    Task<Tenant?> ByEmail(string email, CancellationToken ct = default);
    Task<Tenant?> BySlug(string slug, CancellationToken ct = default);
    Task<Tenant?> ByWhatsAppNumber(string phoneNumberId, CancellationToken ct = default);
    Task<bool> SlugExists(string slug, CancellationToken ct = default);
    void Add(Tenant tenant);
}

public interface IDocumentRepository
{
    Task<List<Document>> List(Guid tenantId, CancellationToken ct = default);
    Task<Document?> ById(Guid tenantId, Guid id, CancellationToken ct = default);
    void Add(Document document);
    void Remove(Document document);
    void AddChunks(IEnumerable<Chunk> chunks);
    void RemoveChunksFor(Guid documentId);
    Task<List<Chunk>> ChunksForTenant(Guid tenantId, CancellationToken ct = default);
    Task<List<Chunk>> ChunksForDocument(Guid documentId, CancellationToken ct = default);
}

public interface ISlotRepository
{
    Task<List<Slot>> List(Guid tenantId, CancellationToken ct = default);
    Task<List<Slot>> FreeForTenant(Guid tenantId, CancellationToken ct = default);
    Task<Slot?> ById(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<List<Slot>> ByIds(IEnumerable<Guid> ids, CancellationToken ct = default);
    void Add(Slot slot);
    void Remove(Slot slot);
}

public interface IConversationRepository
{
    Task<Conversation?> ById(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<Conversation?> ByContact(Guid tenantId, string channel, string contact, CancellationToken ct = default);
    Task<List<Conversation>> List(Guid tenantId, int take = 100, CancellationToken ct = default);
    void Add(Conversation conversation);
    void AddMessage(Message message);
    void RemoveMessagesFor(Guid conversationId);
    void Remove(Conversation conversation);
    Task<string?> LastMessageText(Guid conversationId, CancellationToken ct = default);
    Task<string?> LastCustomerMessageText(Guid conversationId, CancellationToken ct = default);
    Task<List<Message>> Messages(Guid conversationId, CancellationToken ct = default);
}

public interface IServiceRepository
{
    Task<List<Service>> List(Guid tenantId, CancellationToken ct = default);
    Task<Service?> ById(Guid tenantId, Guid id, CancellationToken ct = default);
    void Add(Service service);
    void Remove(Service service);
}

public interface IBookingRepository
{
    void Add(Booking booking);
    Task<List<Booking>> List(Guid tenantId, int take = 200, CancellationToken ct = default);
    Task<Booking?> LatestForConversation(Guid conversationId, CancellationToken ct = default);
    Task<Booking?> ById(Guid tenantId, Guid id, CancellationToken ct = default);
    void Remove(Booking booking);
}
