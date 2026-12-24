using Humans.Tickets.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Tickets.Data.Configurations;

internal sealed class EventParticipationConfiguration : IEntityTypeConfiguration<EventParticipation>
{
    public void Configure(EntityTypeBuilder<EventParticipation> builder)
    {
        builder.ToTable("ticket_event_participations");

        builder.HasKey(ep => ep.Id);

        builder.Property(ep => ep.UserId)
            .IsRequired();

        // The default the migration gave the column when it became required.
        builder.Property(ep => ep.EventSettingsId).HasDefaultValue(Guid.Empty);

        // Nullable: a cleared row (see EventParticipation.Status).
        builder.Property(ep => ep.Status)
            .HasConversion<string>()
            .HasMaxLength(50);

        builder.Property(ep => ep.Source)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.HasIndex(ep => new { ep.UserId, ep.EventSettingsId })
            .IsUnique();
    }
}
