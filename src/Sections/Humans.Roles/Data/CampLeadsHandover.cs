using Humans.Audit.Contracts;
using Humans.Base.Interfaces;
using Humans.Roles.Contracts;
using Humans.Roles.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.Roles.Data;

/// <summary>
/// Moves the camp leads Camps holds once per season into each camp's coordinator role here, deleting the old rows.
/// Until it has run, Camps reads both.
/// </summary>
/// <remarks>
/// A camp that already has the role here got a lead since this version was installed, and the others join it. Deleted
/// and merged accounts are not seated.
/// </remarks>
internal static class CampLeadsHandover
{
    internal const string Key = "camps.move-leads";

    // CampOwner.Kind and CampSystemRoles.CampLeadName in Humans.Camps, which is out of reach from here.
    private const string CampKind = "Camp";
    private const string RoleName = "Camp Lead";

    // Every lead is an active member of the season; a row that is not gives no lead, so it stays.
    private const string FromSeasonLeads = """
        FROM camp_role_assignments a
        JOIN camp_role_definitions d ON d."Id" = a."CampRoleDefinitionId" AND d."SpecialRole" = 'Lead'
        JOIN camp_members m ON m."Id" = a."CampMemberId" AND m."Status" = 'Active'
        JOIN camp_seasons s ON s."Id" = a."CampSeasonId"
        JOIN camps c ON c."Id" = s."CampId"
        """;

    private const string FindLeads = $"""
        CREATE TEMP TABLE moving_leads ON COMMIT DROP AS
        SELECT DISTINCT ON (s."CampId", m."UserId") s."CampId" AS camp_id, c."Slug" AS camp, m."UserId" AS user_id,
            a."AssignedAt" AS assigned_at
        {FromSeasonLeads}
        JOIN users u ON u."Id" = m."UserId" AND u."State" NOT IN ('Deleted', 'Merged')
        ORDER BY s."CampId", m."UserId", a."AssignedAt"
        """;

    private static readonly string CreateRoles = $"""
        WITH created AS (
            INSERT INTO role_definitions ("Id", "OwnerKind", "OwnerId", "Name", "Slug", "SlotCount", "Priorities",
                "SortOrder", "Period", "IsPublic", "IsCoordinator", "PermissionKeys", "CreatedAt", "UpdatedAt")
            SELECT gen_random_uuid(), '{CampKind}', l.camp_id, '{RoleName}', 'camp-lead', GREATEST(d."SlotCount", 1),
                '{nameof(SlotPriority.None)}' || repeat(',{nameof(SlotPriority.None)}', d."SlotCount" - 1),
                0, '{nameof(RolePeriod.YearRound)}', true, true, '', now(), now()
            FROM (SELECT DISTINCT camp_id FROM moving_leads) l
            JOIN camp_role_definitions d ON d."SpecialRole" = 'Lead'
            WHERE NOT EXISTS (SELECT 1 FROM role_definitions r
                WHERE r."OwnerKind" = '{CampKind}' AND r."OwnerId" = l.camp_id AND r."IsCoordinator")
            RETURNING "Id", "OwnerId")
        SELECT '{RolesAuditActions.RoleCreated.Name}' AS action, '{RoleService.AuditSubjectType}' AS subject_type,
            r."Id" AS subject_id, 'Role ''{RoleName}'' created on ' || c."Slug" AS description,
            '{CampKind}' AS target_type, r."OwnerId" AS target_id
        FROM created r
        JOIN camps c ON c."Id" = r."OwnerId"
        """;

    private static readonly string SeatLeads = $"""
        WITH seated AS (
            INSERT INTO role_assignments ("Id", "RoleId", "UserId", "Slot", "AssignedAt")
            SELECT gen_random_uuid(), r."Id", l.user_id,
                coalesce((SELECT max(a."Slot") FROM role_assignments a WHERE a."RoleId" = r."Id"), -1)
                    + row_number() OVER (PARTITION BY r."Id" ORDER BY l.assigned_at, l.user_id),
                l.assigned_at
            FROM moving_leads l
            JOIN role_definitions r ON r."OwnerKind" = '{CampKind}' AND r."OwnerId" = l.camp_id AND r."IsCoordinator"
            WHERE NOT EXISTS (SELECT 1 FROM role_assignments a WHERE a."RoleId" = r."Id" AND a."UserId" = l.user_id)
            RETURNING "RoleId", "UserId")
        SELECT '{RolesAuditActions.HolderAdded.Name}' AS action, '{RoleService.AuditSubjectType}' AS subject_type,
            s."RoleId" AS subject_id,
            'Moved into role ''{RoleName}'' on ' || c."Slug" || ' from its seasons' AS description,
            '{AuditSubjectTypes.User}' AS target_type, s."UserId" AS target_id
        FROM seated s
        JOIN role_definitions r ON r."Id" = s."RoleId"
        JOIN camps c ON c."Id" = r."OwnerId"
        """;

    private static readonly string GrowRoles = $"""
        UPDATE role_definitions r
        SET "SlotCount" = n.slots,
            "Priorities" = r."Priorities" || repeat(',{nameof(SlotPriority.None)}', n.slots - r."SlotCount"),
            "UpdatedAt" = now()
        FROM (SELECT a."RoleId" AS role_id, max(a."Slot") + 1 AS slots FROM role_assignments a GROUP BY a."RoleId") n
        WHERE n.role_id = r."Id" AND n.slots > r."SlotCount" AND r."OwnerKind" = '{CampKind}' AND r."IsCoordinator"
        """;

    private const string DeleteSeasonLeads = $"""
        DELETE FROM camp_role_assignments WHERE "Id" IN (SELECT a."Id" {FromSeasonLeads})
        """;

    internal static readonly Handover Handover = new(Key, "Roles",
        "Move camp leads from the camp's seasons to a role of the camp",
        "CampLeads' reading and deleting of leads still on a season, and Camps as a permission source",
        $"""
        SELECT s."CampId" AS "Camp id", c."Slug" AS "Camp", m."UserId" AS "Lead", count(*) AS "Seasons"
        {FromSeasonLeads}
        GROUP BY s."CampId", c."Slug", m."UserId"
        ORDER BY c."Slug", m."UserId"
        """,
        [FindLeads, CreateRoles, SeatLeads, GrowRoles, DeleteSeasonLeads],
        [RolesAuditActions.RoleCreated, RolesAuditActions.HolderAdded],
        [
            // Until then role_assignments is Auth's table.
            new MigrationStep("Auth", "20261113002711_RenameRoleAssignmentsToAuthPrefix"),
            new MigrationStep("Roles", "20261217123908_AddRoleGoogleGroup"),
            new MigrationStep("Camps", "20261223125756_RequireCampSeasonEventDropYear"),
            new MigrationStep("Users", "20261206153347_DropUserProfilePictureUrl"),
        ])
    {
        // Until it has run, a deleted account can still look like a live one here.
        AfterHandover = "users.tombstone-state",
        Reload = (services, _) =>
        {
            services.GetRequiredService<CachingRoleService>().Clear();
            return Task.CompletedTask;
        },
    };
}
