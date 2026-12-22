using Microsoft.EntityFrameworkCore;
using Wakil.Application.Common.Interfaces;
using Wakil.Domain.Entities;
using Wakil.Infrastructure.Persistence;

namespace Wakil.Infrastructure.Persistence.Repositories;

public class TenantRepository : ITenantRepository
{
    private readonly AppDbContext _db;
    public TenantRepository(AppDbContext db) => _db = db;

    public Task<Tenant?> ById(Guid id, CancellationToken ct = default) =>
        _db.Tenants.FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<Tenant?> ByEmail(string email, CancellationToken ct = default) =>
        _db.Tenants.FirstOrDefaultAsync(t => t.Email == email, ct);

    public Task<Tenant?> BySlug(string slug, CancellationToken ct = default) =>
        _db.Tenants.FirstOrDefaultAsync(t => t.Slug == slug, ct);

    public Task<Tenant?> ByWhatsAppNumber(string phoneNumberId, CancellationToken ct = default) =>
        _db.Tenants.FirstOrDefaultAsync(t => t.WhatsAppPhoneNumberId == phoneNumberId, ct);

    public Task<bool> SlugExists(string slug, CancellationToken ct = default) =>
        _db.Tenants.AnyAsync(t => t.Slug == slug, ct);

    public void Add(Tenant tenant) => _db.Tenants.Add(tenant);
}

public class DocumentRepository : IDocumentRepository
{
    private readonly AppDbContext _db;
    public DocumentRepository(AppDbContext db) => _db = db;

    public Task<List<Document>> List(Guid tenantId, CancellationToken ct = default) =>
        _db.Documents.Where(d => d.TenantId == tenantId)
            .OrderByDescending(d => d.UploadedAt).ToListAsync(ct);

    public Task<Document?> ById(Guid tenantId, Guid id, CancellationToken ct = default) =>
        _db.Documents.FirstOrDefaultAsync(d => d.Id == id && d.TenantId == tenantId, ct);

    public void Add(Document document) => _db.Documents.Add(document);

    public void Remove(Document document) => _db.Documents.Remove(document);

    public void AddChunks(IEnumerable<Chunk> chunks) => _db.Chunks.AddRange(chunks);

    public void RemoveChunksFor(Guid documentId) =>
        _db.Chunks.RemoveRange(_db.Chunks.Where(c => c.DocumentId == documentId));

    // Newest document first: when two chunks score the same, the newer document wins the tie
    // (retrieval keeps the input order for equal scores), so an old leftover sheet cannot
    // outrank the file that replaced it.
    public Task<List<Chunk>> ChunksForTenant(Guid tenantId, CancellationToken ct = default) =>
        _db.Chunks.Where(c => c.TenantId == tenantId)
            .Join(_db.Documents, c => c.DocumentId, d => d.Id, (c, d) => new { Chunk = c, d.UploadedAt })
            .OrderByDescending(x => x.UploadedAt)
            .ThenBy(x => x.Chunk.Ordinal)
            .Select(x => x.Chunk)
            .ToListAsync(ct);

    public Task<List<Chunk>> ChunksForDocument(Guid documentId, CancellationToken ct = default) =>
        _db.Chunks.Where(c => c.DocumentId == documentId)
            .OrderBy(c => c.Ordinal)
            .ToListAsync(ct);
}

public class SlotRepository : ISlotRepository
{
    private readonly AppDbContext _db;
    public SlotRepository(AppDbContext db) => _db = db;

    public Task<List<Slot>> List(Guid tenantId, CancellationToken ct = default) =>
        _db.Slots.Where(s => s.TenantId == tenantId).OrderBy(s => s.StartsAt).ToListAsync(ct);

    public Task<List<Slot>> FreeForTenant(Guid tenantId, CancellationToken ct = default) =>
        _db.Slots.Where(s => s.TenantId == tenantId && !s.IsBooked && s.StartsAt > DateTime.UtcNow)
            .OrderBy(s => s.StartsAt).ToListAsync(ct);

    public Task<Slot?> ById(Guid tenantId, Guid id, CancellationToken ct = default) =>
        _db.Slots.FirstOrDefaultAsync(s => s.Id == id && s.TenantId == tenantId, ct);

    public Task<List<Slot>> ByIds(IEnumerable<Guid> ids, CancellationToken ct = default) =>
        _db.Slots.Where(s => ids.Contains(s.Id)).ToListAsync(ct);

    public void Add(Slot slot) => _db.Slots.Add(slot);

    public void Remove(Slot slot) => _db.Slots.Remove(slot);
}

public class ConversationRepository : IConversationRepository
{
    private readonly AppDbContext _db;
    public ConversationRepository(AppDbContext db) => _db = db;

    public Task<Conversation?> ById(Guid tenantId, Guid id, CancellationToken ct = default) =>
        _db.Conversations.FirstOrDefaultAsync(c => c.Id == id && c.TenantId == tenantId, ct);

    public Task<Conversation?> ByContact(Guid tenantId, string channel, string contact, CancellationToken ct = default) =>
        _db.Conversations.Where(c => c.TenantId == tenantId && c.Channel == channel && c.ExternalContact == contact)
            .OrderByDescending(c => c.CreatedAt).FirstOrDefaultAsync(ct);

    public Task<List<Conversation>> List(Guid tenantId, int take = 100, CancellationToken ct = default) =>
        _db.Conversations.Where(c => c.TenantId == tenantId)
            .OrderByDescending(c => c.CreatedAt).Take(take).ToListAsync(ct);

    public void Add(Conversation conversation) => _db.Conversations.Add(conversation);

    public void AddMessage(Message message) => _db.Messages.Add(message);

    public void RemoveMessagesFor(Guid conversationId) =>
        _db.Messages.RemoveRange(_db.Messages.Where(m => m.ConversationId == conversationId));

    public void Remove(Conversation conversation) => _db.Conversations.Remove(conversation);

    public Task<string?> LastMessageText(Guid conversationId, CancellationToken ct = default) =>
        _db.Messages.Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.Ts).Select(m => m.Text).FirstOrDefaultAsync(ct);

    public Task<string?> LastCustomerMessageText(Guid conversationId, CancellationToken ct = default) =>
        _db.Messages.Where(m => m.ConversationId == conversationId && m.FromCustomer)
            .OrderByDescending(m => m.Ts).Select(m => m.Text).FirstOrDefaultAsync(ct);

    public Task<List<Message>> Messages(Guid conversationId, CancellationToken ct = default) =>
        _db.Messages.Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.Ts).ToListAsync(ct);
}

public class ServiceRepository : IServiceRepository
{
    private readonly AppDbContext _db;
    public ServiceRepository(AppDbContext db) => _db = db;

    public Task<List<Service>> List(Guid tenantId, CancellationToken ct = default) =>
        _db.Services.Where(s => s.TenantId == tenantId)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.NameEn).ToListAsync(ct);

    public Task<Service?> ById(Guid tenantId, Guid id, CancellationToken ct = default) =>
        _db.Services.FirstOrDefaultAsync(s => s.Id == id && s.TenantId == tenantId, ct);

    public void Add(Service service) => _db.Services.Add(service);

    public void Remove(Service service) => _db.Services.Remove(service);
}

public class BookingRepository : IBookingRepository
{
    private readonly AppDbContext _db;
    public BookingRepository(AppDbContext db) => _db = db;

    public void Add(Booking booking) => _db.Bookings.Add(booking);

    public Task<List<Booking>> List(Guid tenantId, int take = 200, CancellationToken ct = default) =>
        _db.Bookings.Where(b => b.TenantId == tenantId)
            .OrderByDescending(b => b.CreatedAt).Take(take).ToListAsync(ct);

    public Task<Booking?> LatestForConversation(Guid conversationId, CancellationToken ct = default) =>
        _db.Bookings.Where(b => b.ConversationId == conversationId)
            .OrderByDescending(b => b.CreatedAt).FirstOrDefaultAsync(ct);

    public Task<Booking?> ById(Guid tenantId, Guid id, CancellationToken ct = default) =>
        _db.Bookings.FirstOrDefaultAsync(b => b.Id == id && b.TenantId == tenantId, ct);

    public void Remove(Booking booking) => _db.Bookings.Remove(booking);
}
