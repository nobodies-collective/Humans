using NodaTime;

namespace Humans.Camps.Domain;

/// <summary>
/// What is left of the roles Camps held itself until the <c>camps.move-leads</c> and <c>camps.move-season-roles</c>
/// handovers: rows of people who had left the season. They give no role, and only the GDPR export and erasure read them
/// until the table is dropped.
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
