namespace Humans.Camps.Data;

/// <summary>
/// One human filling one role as one season shows it. A camp lead appears once in every season of the camp.
/// </summary>
internal sealed record CampRoleHolder(
    CampRoleDefinition Definition,
    Guid CampSeasonId,
    Guid EventSettingsId,
    Guid UserId);
