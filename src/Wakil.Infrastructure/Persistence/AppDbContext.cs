using Microsoft.EntityFrameworkCore;
using Wakil.Application.Common.Interfaces;
using Wakil.Domain.Entities;

namespace Wakil.Infrastructure.Persistence;

// The DbContext doubles as the Unit of Work.
public class AppDbContext : DbContext, IUnitOfWork
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<Chunk> Chunks => Set<Chunk>();
    public DbSet<Slot> Slots => Set<Slot>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<AppKv> AppKv => Set<AppKv>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Tenant>().HasIndex(t => t.Email).IsUnique();
        b.Entity<Tenant>().HasIndex(t => t.Slug).IsUnique();
        b.Entity<Tenant>().Property(t => t.Type).HasConversion<string>();
        b.Entity<Chunk>().HasIndex(c => c.TenantId);
        b.Entity<Slot>().HasIndex(s => s.TenantId);
        b.Entity<Conversation>().HasIndex(c => c.TenantId);
        b.Entity<Message>().HasIndex(m => m.ConversationId);
        b.Entity<Booking>().HasIndex(x => x.TenantId);
        b.Entity<Service>().HasIndex(x => x.TenantId);
        b.Entity<PushSubscription>().HasIndex(x => x.TenantId);
        b.Entity<AppKv>().HasKey(x => x.Key);
    }
}
