using NodaTime;

namespace Humans.Containers.Domain;

internal sealed class ContainerPlacement
{
    public Guid ContainerId { get; init; }

    /// <summary>The event this placement belongs to; with the container, the key.</summary>
    public Guid EventSettingsId { get; init; }

    public string? LocationGeoJson { get; set; }
    public string? PlacementNotes { get; set; }
    public string? PlacementImageStoragePath { get; set; }
    public string? PlacementImageContentType { get; set; }
    public string? PlacementImageFileName { get; set; }

    public Instant CreatedAt { get; init; }
    public Instant UpdatedAt { get; set; }
}
