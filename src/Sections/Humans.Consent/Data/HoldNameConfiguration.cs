using Humans.Consent.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Consent.Data;

internal sealed class HoldNameConfiguration : IEntityTypeConfiguration<HoldName>
{
    public void Configure(EntityTypeBuilder<HoldName> builder)
    {
        builder.ToTable("consent_hold_names");

        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();

        builder.Property(h => h.Name)
            .HasMaxLength(HoldName.MaxNameLength)
            .IsRequired();

        builder.Property(h => h.Note)
            .HasMaxLength(HoldName.MaxNoteLength);

        builder.Property(h => h.AddedAt)
            .IsRequired();
    }
}
