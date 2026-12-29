using Humans.Google.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Google.Data.Configurations;

internal sealed class GoogleSyncOutboxEntryConfiguration : IEntityTypeConfiguration<GoogleSyncOutboxEntry>
{
    public void Configure(EntityTypeBuilder<GoogleSyncOutboxEntry> builder)
    {
        builder.ToTable("google_sync_outbox");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.EventType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.DeduplicationKey)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(e => e.LastError)
            .HasMaxLength(4000);

        builder.Property(e => e.RetryCount)
            .IsRequired();

        builder.Property(e => e.OccurredAt)
            .IsRequired();

        builder.Property(e => e.FailedPermanently)
            .IsRequired();

        builder.HasIndex(e => new { e.ProcessedAt, e.OccurredAt });
        builder.HasIndex(e => new { e.TeamId, e.UserId, e.ProcessedAt });
        builder.HasIndex(e => e.DeduplicationKey)
            .IsUnique();
    }
}
