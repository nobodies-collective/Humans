using Humans.Containers.Contracts;

namespace Humans.Containers.Models;

internal enum ContainerPlacementState
{
    Placed,
}

internal sealed class ContainerIndexViewModel
{
    public Guid CampId { get; set; }
    public string CampSlug { get; set; } = string.Empty;
    public string CampName { get; set; } = string.Empty;
    public List<ContainerDto> Containers { get; set; } = [];
    public Dictionary<Guid, ContainerPlacementDto> PlacementsByContainerId { get; set; } = new();
    public Guid EventId { get; set; }
    public bool CanPlace { get; set; }

    /// <summary>The <see cref="ContainerFormFields.Key"/> of the form whose save was refused.</summary>
    public Guid? RefusedKey { get; set; }
    public ContainerFormModel? Refused { get; set; }
}
