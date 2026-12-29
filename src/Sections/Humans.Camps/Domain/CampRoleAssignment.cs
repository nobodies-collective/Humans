using NodaTime;

namespace Humans.Camps.Domain;

/// <summary>
/// One human in one role of one camp-season, not moved to Roles yet. Nothing adds a row any more; the
/// <c>camps.move-leads</c> and <c>camps.move-season-roles</c> handovers empty the table.
/// </summary>
internal sealed class CampRoleAssignment
{
    public Guid Id { get; init; }

    public Guid CampSeasonId { get; init; }
    public CampSeason CampSeason { get; set; } = null!;

    public Guid CampRoleDefinitionId { get; init; }
    public CampRoleDefinition Definition { get; set; } = null!;

    public Guid CampMemberId { get; init; }
    public CampMember CampMember { get; set; } = null!;

    public Instant AssignedAt { get; init; }

    public Guid AssignedByUserId { get; init; }
}
