using Humans.Events.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Events.Data.Configurations;

internal sealed class EventSectionSettingsConfiguration : IEntityTypeConfiguration<EventSectionSettings>
{
    public void Configure(EntityTypeBuilder<EventSectionSettings> builder)
    {
        builder.ToTable("event_section_settings");
        builder.HasKey(s => s.Id);

        builder.OwnsOne(s => s.OpenWindow, window =>
        {
            window.Property(w => w.OpensAt).HasColumnName("OpensAt");
            window.Property(w => w.ClosesAt).HasColumnName("ClosesAt");
            window.Property(w => w.Override).HasColumnName("Override");
        });
        builder.Navigation(s => s.OpenWindow).IsRequired();
    }
}
