using Humans.Consent.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Consent.Data;

internal sealed class NameCheckConfiguration : IEntityTypeConfiguration<NameCheck>
{
    public void Configure(EntityTypeBuilder<NameCheck> builder)
    {
        builder.ToTable("consent_name_checks");

        builder.HasKey(c => c.UserId);
        builder.Property(c => c.UserId).ValueGeneratedNever();

        builder.Property(c => c.Name)
            .HasMaxLength(NameCheck.MaxNameLength)
            .IsRequired();

        builder.Property(c => c.Reason)
            .HasMaxLength(NameCheck.MaxReasonLength);

        builder.Property(c => c.CheckedAt)
            .IsRequired();
    }
}
