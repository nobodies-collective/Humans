using Humans.Audit.Contracts;
using Humans.Base.Interfaces;

namespace Humans.Auth.Data;

/// <summary>
/// Rewrites system roles stored under a role's old name to its current one, ended rows included, so history reads
/// under the current name. A handover, so a deployment that never pressed the button still gets it once retired.
/// </summary>
internal static class RoleRenamesHandover
{
    internal const string Key = "auth.role-renames";

    // Frozen: the renames shipped up to the handover's retirement. Reads only the stored name, never the catalog, so a
    // later rename brings its own handover. auth_role_permissions postdates every rename here.
    private const string Renames = """
        renames AS (
            SELECT * FROM (VALUES
                ('HumanAdmin', 'UsersAdmin'),
                ('CampAdmin', 'CampsAdmin'),
                ('TicketAdmin', 'TicketsAdmin'),
                ('VolunteerCoordinator', 'ShiftsAdmin'),
                ('EETeamAdmin', 'EarlyEntryAdmin'),
                ('ConsentCoordinator', 'ConsentAdmin')) AS v(stored, current_name))
        """;

    internal static readonly Handover Handover = new(Key, "Auth",
        "Rewrite system roles stored under a former role name (HumanAdmin, CampAdmin, TicketAdmin, VolunteerCoordinator, EETeamAdmin, ConsentCoordinator) to the current name",
        "Nothing: once production reports done it is marked Retired, so start-up runs it on every other deployment",
        $"""
        WITH {Renames}
        SELECT a."UserId" AS "User", a."RoleName" AS "Stored role", r.current_name AS "Current role",
            coalesce(a."ValidTo"::text, 'open') AS "Valid to"
        FROM auth_role_assignments a
        JOIN renames r ON r.stored = a."RoleName"
        ORDER BY a."UserId", a."ValidFrom"
        """,
        [
            $"""
            WITH {Renames},
            changed AS (
                UPDATE auth_role_assignments a SET "RoleName" = r.current_name
                FROM renames r
                WHERE a."RoleName" = r.stored
                RETURNING a."UserId", r.stored, r.current_name)
            SELECT '{AuthAuditActions.RoleRenamed.Name}' AS action, '{AuditSubjectTypes.User}' AS subject_type,
                "UserId" AS subject_id, 'Role ''' || stored || ''' stored as ''' || current_name || '''' AS description
            FROM changed
            """,
        ],
        [AuthAuditActions.RoleRenamed],
        [new MigrationStep("Auth", "20261113002711_RenameRoleAssignmentsToAuthPrefix")]);
}
