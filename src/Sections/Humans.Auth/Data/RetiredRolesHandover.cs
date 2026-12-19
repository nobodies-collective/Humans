using Humans.Audit.Contracts;
using Humans.Base.Interfaces;

namespace Humans.Auth.Data;

/// <summary>
/// Ends every active system role stored under a retired role's name, auditing each as revoked, so role lists and
/// holder counts stop showing them. A handover, so a deployment that never pressed the button still gets it once
/// retired.
/// </summary>
internal static class RetiredRolesHandover
{
    internal const string Key = "auth.end-retired-roles";

    // Frozen: every role name removed outright up to the handover's retirement. Never computed from the catalog: start-up
    // reruns a retired handover whenever it finds rows, so a computed list would end any role added later.
    private const string Active = """
        a."RoleName" IN ('FeedbackAdmin', 'NoInfoAdmin', 'ShiftsNoInfo')
            AND a."ValidFrom" <= now() AND (a."ValidTo" IS NULL OR a."ValidTo" > now())
        """;

    internal static readonly Handover Handover = new(Key, "Auth",
        "End active system roles stored under a name no section declares any more (FeedbackAdmin, NoInfoAdmin, ShiftsNoInfo), auditing each as revoked",
        "Nothing: once production reports done it is marked Retired, so start-up runs it on every other deployment",
        $"""
        SELECT a."UserId" AS "User", a."RoleName" AS "Stored role", a."ValidFrom" AS "Valid from"
        FROM auth_role_assignments a
        WHERE {Active}
        ORDER BY a."UserId", a."ValidFrom"
        """,
        [
            $"""
            WITH ended AS (
                UPDATE auth_role_assignments a SET "ValidTo" = now()
                WHERE {Active}
                RETURNING a."UserId", a."RoleName")
            SELECT '{AuthAuditActions.RoleRevoked.Name}' AS action, '{AuditSubjectTypes.User}' AS subject_type,
                "UserId" AS subject_id, '''' || "RoleName" || ''' (retired role)' AS description
            FROM ended
            """,
        ],
        [AuthAuditActions.RoleRevoked],
        [new MigrationStep("Auth", "20261113002711_RenameRoleAssignmentsToAuthPrefix")]);
}
