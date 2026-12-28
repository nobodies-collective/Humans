using Humans.Containers.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Containers.Data.Configurations;

internal sealed class ContainerPlacementConfiguration : IEntityTypeConfiguration<ContainerPlacement>
{
    public void Configure(EntityTypeBuilder<ContainerPlacement> builder)
    {
        builder.ToTable("container_placements");

        builder.HasKey(p => new { p.ContainerId, p.EventSettingsId });

        // The default the migration gave the column when it became required.
        builder.Property(p => p.EventSettingsId).HasDefaultValue(Guid.Empty);

        builder.Property(p => p.LocationGeoJson).HasColumnType("text");
        builder.Property(p => p.PlacementNotes).HasMaxLength(5000);
        builder.Property(p => p.PlacementImageStoragePath).HasMaxLength(512);
        builder.Property(p => p.PlacementImageContentType).HasMaxLength(64);
        builder.Property(p => p.PlacementImageFileName).HasMaxLength(256);

        builder.HasIndex(p => p.EventSettingsId);
    }
}
