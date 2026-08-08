using Bridge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bridge.Infrastructure;

public class BridgeDbContext : DbContext
{
    public BridgeDbContext(DbContextOptions<BridgeDbContext> options) : base(options) { }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<BridgeMapping> BridgeMappings => Set<BridgeMapping>();
    public DbSet<BridgeMessage> BridgeMessages => Set<BridgeMessage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Tenant>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).IsRequired().HasMaxLength(64);
            e.Property(x => x.Name).IsRequired().HasMaxLength(256);
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<Conversation>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ExternalConversationId).HasMaxLength(256);
            e.Property(x => x.DisplayName).IsRequired().HasMaxLength(512);
            e.Property(x => x.Fingerprint).HasMaxLength(128);
            e.HasIndex(x => new { x.Platform, x.ExternalConversationId });
            e.HasIndex(x => new { x.TenantId, x.Platform });
        });

        b.Entity<BridgeMapping>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.TenantId);
            e.HasIndex(x => new { x.ZaloConversationId, x.ViberConversationId }).IsUnique();
        });

        b.Entity<BridgeMessage>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.SourceMessageId).HasMaxLength(256);
            e.Property(x => x.DestinationMessageId).HasMaxLength(256);
            e.Property(x => x.SenderId).HasMaxLength(256);
            e.Property(x => x.SenderName).IsRequired().HasMaxLength(256);
            e.Property(x => x.Error).HasMaxLength(2048);
            e.HasIndex(x => new { x.TenantId, x.Status });
            e.HasIndex(x => new { x.SourcePlatform, x.SourceMessageId });
            e.HasIndex(x => x.CreatedAt);
        });
    }
}
