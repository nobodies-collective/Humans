namespace Humans.Camps.Services;

internal sealed record CampRolesPanelData(IReadOnlyList<CampRolesPanelRow> Rows);

internal sealed record CampRolesPanelRow(CampRoleDefinition Definition, IReadOnlyList<CampRolesPanelSlot> Holders);

internal sealed record CampRolesPanelSlot(Guid AssignmentId, Guid UserId);
