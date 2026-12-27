using Humans.Events.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Events.Data.Configurations;

internal sealed class EventGuideSettingsConfiguration : IEntityTypeConfiguration<EventGuideSettings>
{
    public void Configure(EntityTypeBuilder<EventGuideSettings> builder)
    {
        builder.ToTable("event_guide_settings");
        builder.HasKey(g => g.Id);

        builder.HasIndex(g => g.EventSettingsId).IsUnique();

        builder.OwnsOne(g => g.SubmissionWindow, window =>
        {
            window.Property(w => w.OpensAt).HasColumnName("SubmissionOpenAt").IsRequired();
            window.Property(w => w.ClosesAt).HasColumnName("SubmissionCloseAt").IsRequired();
            window.Property(w => w.Override).HasColumnName("SubmissionOverride");
        });
        builder.Navigation(g => g.SubmissionWindow).IsRequired();
    }
}
