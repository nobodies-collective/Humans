using NodaTime;

namespace Humans.Camps.Data;

/// <summary>
/// One human filling one role as one season shows it. A camp lead appears once in every season of the camp, and has no
/// assignment here unless a season still holds it.
/// </summary>
internal sealed record CampRoleHolder(
    Guid? AssignmentId,
    CampRoleDefinition Definition,
    Guid CampSeasonId,
    Guid EventSettingsId,
    Guid UserId,
    Instant? AssignedAt);
