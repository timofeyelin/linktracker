using LinkTracker.Scrapper.DataAccess.Orm.Orm.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.DataAccess.Orm.Orm;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<TgChatEntity> TgChats { get; set; } = null!;
    public DbSet<LinkEntity> Links { get; set; } = null!;
    public DbSet<SubscriptionEntity> Subscriptions { get; set; } = null!;
    public DbSet<TagEntity> Tags { get; set; } = null!;
    public DbSet<SubscriptionTagEntity> SubscriptionTags { get; set; } = null!;
    public DbSet<OutboxMessageEntity> OutboxMessages { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OutboxMessageEntity>(entity =>
        {
            entity.ToTable("outbox_messages");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Payload)
                .HasColumnType("jsonb")
                .IsRequired();

            entity.Property(e => e.Error)
                .HasColumnName("error_text");

            entity.HasIndex(e => e.CreatedAt)
                .HasDatabaseName("ix_outbox_unprocessed")
                .HasFilter("processed_at IS NULL");
        });

        modelBuilder.Entity<TgChatEntity>(entity =>
        {
            entity.HasKey(e => e.ChatId);
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .ValueGeneratedOnAdd();
        });

        modelBuilder.Entity<LinkEntity>(entity =>
        {
            entity.HasIndex(e => e.Url).IsUnique();


            entity.HasIndex(e => e.LastCheckedAt).HasDatabaseName("ix_links_last_checked");

            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .ValueGeneratedOnAdd();
        });

        modelBuilder.Entity<SubscriptionEntity>(entity =>
        {
            entity.HasIndex(e => new { e.ChatId, e.LinkId }).IsUnique();
            entity.HasIndex(e => new { e.Id, e.ChatId }).IsUnique();
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .ValueGeneratedOnAdd();
        });

        modelBuilder.Entity<TagEntity>(entity =>
        {
            entity.HasIndex(e => new { e.Id, e.ChatId }).IsUnique();
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .ValueGeneratedOnAdd();
        });

        modelBuilder.Entity<SubscriptionTagEntity>(entity =>
        {
            entity.HasKey(e => new { e.SubscriptionId, e.TagId });

            entity.HasOne(e => e.Subscription)
                .WithMany(s => s.SubscriptionTags)
                .HasForeignKey(e => new { e.SubscriptionId, e.ChatId })
                .HasPrincipalKey(s => new { s.Id, s.ChatId })
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Tag)
                .WithMany(t => t.SubscriptionTags)
                .HasForeignKey(e => new { e.TagId, e.ChatId })
                .HasPrincipalKey(t => new { t.Id, t.ChatId })
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}