using Humans.Base.Attributes;
using NodaTime;

namespace Humans.Camps.Domain;

/// <summary>Global: one definition applies across every camp-season.</summary>
internal sealed class CampRoleDefinition
{
    public Guid Id { get; init; }

    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The per-role component of the Google Group key (<c>barrios-{year}-{slug}@{domain}</c>). Empty until the role
    /// needs a group, so several rows may share the empty slug.
    /// </summary>
    public string Slug { get; set; } = string.Empty;

    [MarkdownContent]
    public string? Description { get; set; }

    /// <summary>Places for a camp smaller than the first of <see cref="SizeSteps"/>. 0 = a camp that size doesn't need the role.</summary>
    public int SlotCount { get; set; } = 1;

    /// <summary>Smallest camp first. Null when every camp has <see cref="SlotCount"/> places.</summary>
    public List<CampRoleSizeStep>? SizeSteps { get; set; }

    /// <summary>
    /// How many places must be filled for the camp to be compliant; a camp with fewer places has to fill those.
    /// 0 = role not tracked in the compliance report.
    /// </summary>
    public int MinimumRequired { get; set; } = 1;

    public int SortOrder { get; set; }

    public Instant CreatedAt { get; init; }
    public Instant UpdatedAt { get; set; }

    /// <summary>Soft-delete: deactivated roles preserve historical assignments but are hidden from new-assignment UI.</summary>
    public Instant? DeactivatedAt { get; set; }

    /// <summary>
    /// System-managed rows (Camp Lead, Workshop Lead) carry extra authorization semantics and are immutable except
    /// for <see cref="SlotCount"/>, <see cref="SizeSteps"/> and <see cref="Description"/>, enforced in <c>CampRoleService</c>.
    /// </summary>
    public CampSpecialRole SpecialRole { get; set; } = CampSpecialRole.None;

    public ICollection<CampRoleAssignment> Assignments { get; } = new List<CampRoleAssignment>();

    public bool IsActive => DeactivatedAt is null;

    /// <summary>The places a camp expecting this many humans has.</summary>
    public int PlacesFor(int people) =>
        IsActive ? SizeSteps?.LastOrDefault(step => step.FromPeople <= people)?.Places ?? SlotCount : 0;
}
