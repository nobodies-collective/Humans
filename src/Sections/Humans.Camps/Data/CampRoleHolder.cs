namespace Humans.Camps.Data;

/// <summary>
/// One human filling one role as one season shows it. A camp lead appears once in every season of the camp. There is an
/// assignment only while Camps still holds the role, until its handover has run.
/// </summary>
internal sealed record CampRoleHolder(
    Guid? AssignmentId,
    CampRoleDefinition Definition,
    Guid CampSeasonId,
    Guid EventSettingsId,
    Guid UserId);
