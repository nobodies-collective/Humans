namespace Humans.Camps.Services;

internal sealed record CampComplianceMatrixData(
    CampEventRegistration Event,
    IReadOnlyList<CampRoleDefinitionInfo> Roles,
    IReadOnlyList<CampComplianceMatrixRow> Rows);

/// <summary>
/// One Active/Full camp season. <see cref="Cells"/> is parallel to
/// <see cref="CampComplianceMatrixData.Roles"/>.
/// </summary>
internal sealed record CampComplianceMatrixRow(
    string CampName,
    string CampSlug,
    int JoinedMemberCount,
    int TargetMemberCount,
    IReadOnlyList<CampComplianceMatrixCell> Cells);

/// <summary>Who holds the role, and how many a camp of this size has to have.</summary>
internal sealed record CampComplianceMatrixCell(IReadOnlyList<Guid> AssigneeUserIds, int MinimumRequired);
