using Humans.Audit.Contracts;
using Humans.Base.Interfaces;
using Humans.Teams.Domain;
using Humans.Teams.Services;

namespace Humans.Teams.Data;

/// <summary>
/// Winds down the Asociados, Colaboradores and Board teams now that Governance runs those bodies, and clears the old
/// roles that <c>teams.move-roles</c> has no place for. Handovers, so a deployment that never pressed the button still
/// gets them before the rows are deleted.
/// </summary>
internal static class GovernanceBodyHandovers
{
    internal const string RetireKey = "teams.retire-governance-bodies";
    internal const string RemoveRolesKey = "teams.remove-governance-body-roles";
    internal const string LeftoverRolesKey = "teams.remove-leftover-roles";

    private static readonly string Ids =
        string.Join(", ", TeamService.GovernanceBodyTeamIds.Order().Select(id => $"'{id}'"));

    private static readonly MigrationStep Baseline = new("Teams", "20260811151411_BaselineTeams");
    private static readonly MigrationStep RolesDrop = new("Teams", "20261220210655_DropLegacyTeamRoles");

    internal static readonly IReadOnlyList<Handover> All =
    [
        new(RetireKey, "Teams",
            "Deactivate the Asociados, Colaboradores and Board teams, ending their memberships, now that Governance runs those bodies",
            "The three governance system teams, when their rows are deleted",
            $"""
            SELECT t."Name" AS "Team",
                (SELECT count(*) FROM team_members m WHERE m."TeamId" = t."Id" AND m."LeftAt" IS NULL) AS "Active members"
            FROM teams t
            WHERE t."Id" IN ({Ids}) AND t."IsActive"
            ORDER BY t."Name"
            """,
            [
                $"""
                WITH retired AS (
                    UPDATE teams SET "IsActive" = false, "UpdatedAt" = now()
                    WHERE "Id" IN ({Ids}) AND "IsActive"
                    RETURNING "Id", "Name"),
                closed AS (
                    UPDATE team_members m SET "LeftAt" = now()
                    FROM retired r
                    WHERE m."TeamId" = r."Id" AND m."LeftAt" IS NULL
                    RETURNING m."TeamId", m."UserId", r."Name")
                SELECT DISTINCT '{TeamsAuditActions.TeamMemberRemoved.Name}' AS action, '{nameof(Team)}' AS subject_type,
                    "TeamId" AS subject_id, 'Membership ended when ' || "Name" || ' was deactivated' AS description,
                    '{AuditSubjectTypes.User}' AS target_type, "UserId" AS target_id
                FROM closed
                """,
            ],
            [TeamsAuditActions.TeamMemberRemoved],
            [Baseline])
        {
            Retired = true,
        },
        RemoveRoles(RemoveRolesKey,
            "Delete the role slots left on the Asociados, Colaboradores and Board teams, so the teams themselves can be deleted",
            "The three governance system teams' role slots, when their rows are deleted",
            $"""t."Id" IN ({Ids})""", " before the team was deleted") with
        {
            Before = RolesDrop,
            Retired = true,
        },
        RemoveRoles(LeftoverRolesKey,
            "Delete the old role slots of system and closed teams, which own no roles in Roles",
            "The old team role tables, in their drop PR",
            """(NOT t."IsActive" OR t."SystemTeamType" <> 'None')""", ", which owns no roles") with
        {
            Before = RolesDrop,
            Retired = true,
        },
    ];

    /// <summary>Unassigns every holder, then deletes the old roles, of the teams <paramref name="teams"/> picks.</summary>
    private static Handover RemoveRoles(string key, string title, string retires, string teams, string reason) => new(
        key, "Teams", title, retires,
        $"""
        SELECT t."Name" AS "Team", d."Name" AS "Role", d."IsManagement" AS "Coordinator role",
            (SELECT count(*) FROM team_role_assignments a WHERE a."TeamRoleDefinitionId" = d."Id") AS "Filled slots"
        FROM team_role_definitions d
        JOIN teams t ON t."Id" = d."TeamId"
        WHERE {teams}
        ORDER BY t."Name", d."Name"
        """,
        [
            $"""
            WITH picked AS (
                SELECT a."Id", d."Id" AS definition_id, d."Name" AS role, t."Name" AS team, m."UserId" AS user_id
                FROM team_role_assignments a
                JOIN team_role_definitions d ON d."Id" = a."TeamRoleDefinitionId"
                JOIN team_members m ON m."Id" = a."TeamMemberId"
                JOIN teams t ON t."Id" = d."TeamId"
                WHERE {teams}),
            gone AS (
                DELETE FROM team_role_assignments a USING picked p WHERE a."Id" = p."Id"
                RETURNING p.definition_id, p.role, p.team, p.user_id)
            SELECT DISTINCT '{TeamsAuditActions.TeamRoleUnassigned.Name}' AS action,
                'TeamRoleDefinition' AS subject_type, definition_id AS subject_id,
                'Unassigned from role ''' || role || ''' in ' || team || '{reason}' AS description,
                '{AuditSubjectTypes.User}' AS target_type, user_id AS target_id
            FROM gone
            """,
            $"""
            DELETE FROM team_role_definitions d USING teams t
            WHERE t."Id" = d."TeamId" AND {teams}
            RETURNING '{TeamsAuditActions.TeamRoleDefinitionDeleted.Name}' AS action,
                'TeamRoleDefinition' AS subject_type, d."Id" AS subject_id,
                'Role definition ''' || d."Name" || ''' deleted from team ' || t."Name" || '{reason}' AS description,
                '{nameof(Team)}' AS target_type, t."Id" AS target_id
            """,
        ],
        [TeamsAuditActions.TeamRoleUnassigned, TeamsAuditActions.TeamRoleDefinitionDeleted],
        [Baseline]);
}
