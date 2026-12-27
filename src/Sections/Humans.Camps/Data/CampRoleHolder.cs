using NodaTime;

namespace Humans.Camps.Data;

/// <summary>
/// One human filling one role as one season shows it. A camp lead appears once in every season of the camp, each time
/// with the same <paramref name="Id"/>.
/// </summary>
internal sealed record CampRoleHolder(
    Guid Id,
    CampRoleDefinition Definition,
    Guid CampSeasonId,
    Guid EventSettingsId,
    Guid UserId,
    Instant AssignedAt);
