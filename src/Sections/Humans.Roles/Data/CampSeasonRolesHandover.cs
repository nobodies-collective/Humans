using Humans.Audit.Contracts;
using Humans.Base.Interfaces;
using Humans.Roles.Contracts;
using Humans.Roles.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.Roles.Data;

/// <summary>
/// Gives each camp season the roles of Camps' catalogue as roles of its own, and moves the people Camps holds in them
/// here, deleting the old rows. Until it has run, Camps reads both.
/// </summary>
/// <remarks>
/// A season that already has a role of the same name got it since this version was installed, and the others join it.
/// Every season starts with the catalogue's plain number of places. A role with size steps is only made where somebody
/// holds it: saving the steps already gave the other seasons theirs. Deleted and merged accounts are not seated.
/// </remarks>
internal static class CampSeasonRolesHandover
{
    internal const string Key = "camps.move-season-roles";

    // CampSeasonOwner.Kind in Humans.Camps, which is out of reach from here.
    private const string SeasonKind = "CampSeason";

    // Every holder is an active member of the season; a row that is not gives no role, so it stays.
    private const string FromAssignments = """
        FROM camp_role_assignments a
        JOIN camp_role_definitions d ON d."Id" = a."CampRoleDefinitionId" AND d."SpecialRole" <> 'Lead'
        JOIN camp_members m ON m."Id" = a."CampMemberId" AND m."Status" = 'Active'
        """;

    private const string FindHolders = $"""
        CREATE TEMP TABLE moving_holders ON COMMIT DROP AS
        SELECT a."CampSeasonId" AS season_id, d."Id" AS definition_id, d."Name" AS role, m."UserId" AS user_id,
            a."AssignedAt" AS assigned_at
        {FromAssignments}
        JOIN users u ON u."Id" = m."UserId" AND u."State" NOT IN ('Deleted', 'Merged')
        """;

    private const string SeasonName = """c."Slug" || ', ' || s."Name" """;

    private static readonly string CreateRoles = $"""
        WITH needed AS (
            SELECT s."Id" AS season_id, d.*,
                GREATEST(CASE WHEN d."DeactivatedAt" IS NULL THEN d."SlotCount" ELSE 0 END, h.holders) AS places
            FROM camp_seasons s
            CROSS JOIN camp_role_definitions d
            CROSS JOIN LATERAL (SELECT count(*)::int AS holders FROM moving_holders h
                WHERE h.season_id = s."Id" AND h.definition_id = d."Id") h
            WHERE d."SpecialRole" <> 'Lead'
              AND (h.holders > 0 OR (s."Status" IN ('Pending', 'Active', 'Full') AND d."DeactivatedAt" IS NULL AND d."SlotCount" > 0
                    AND d."SizeSteps" IS NULL))),
        created AS (
            INSERT INTO role_definitions ("Id", "OwnerKind", "OwnerId", "Name", "Slug", "Description", "SlotCount", "Priorities",
                "SortOrder", "Period", "IsPublic", "IsCoordinator", "PermissionKeys", "CreatedAt", "UpdatedAt")
            SELECT gen_random_uuid(), '{SeasonKind}', n.season_id, n."Name",
                coalesce(nullif(n."Slug", ''), trim(BOTH '-' FROM regexp_replace(lower(n."Name"), '[^a-z0-9]+', '-', 'g'))),
                n."Description", n.places,
                (SELECT string_agg(CASE WHEN i <= n."MinimumRequired" THEN '{nameof(SlotPriority.Critical)}' ELSE '{nameof(SlotPriority.None)}' END,
                    ',' ORDER BY i) FROM generate_series(1, n.places) i),
                n."SortOrder", '{nameof(RolePeriod.YearRound)}', true, false, '', now(), now()
            FROM needed n
            WHERE NOT EXISTS (SELECT 1 FROM role_definitions r
                WHERE r."OwnerKind" = '{SeasonKind}' AND r."OwnerId" = n.season_id AND lower(r."Name") = lower(n."Name"))
            RETURNING "Id", "OwnerId", "Name")
        SELECT '{RolesAuditActions.RoleCreated.Name}' AS action, '{RoleService.AuditSubjectType}' AS subject_type,
            r."Id" AS subject_id, 'Role ''' || r."Name" || ''' created on ' || {SeasonName} AS description,
            '{SeasonKind}' AS target_type, r."OwnerId" AS target_id
        FROM created r
        JOIN camp_seasons s ON s."Id" = r."OwnerId"
        JOIN camps c ON c."Id" = s."CampId"
        """;

    private static readonly string SeatHolders = $"""
        WITH seated AS (
            INSERT INTO role_assignments ("Id", "RoleId", "UserId", "Slot", "AssignedAt")
            SELECT gen_random_uuid(), r."Id", h.user_id,
                coalesce((SELECT max(a."Slot") FROM role_assignments a WHERE a."RoleId" = r."Id"), -1)
                    + row_number() OVER (PARTITION BY r."Id" ORDER BY h.assigned_at, h.user_id),
                h.assigned_at
            FROM moving_holders h
            JOIN role_definitions r ON r."OwnerKind" = '{SeasonKind}' AND r."OwnerId" = h.season_id AND lower(r."Name") = lower(h.role)
            WHERE NOT EXISTS (SELECT 1 FROM role_assignments a WHERE a."RoleId" = r."Id" AND a."UserId" = h.user_id)
            RETURNING "RoleId", "UserId")
        SELECT '{RolesAuditActions.HolderAdded.Name}' AS action, '{RoleService.AuditSubjectType}' AS subject_type,
            h."RoleId" AS subject_id,
            'Moved into role ''' || r."Name" || ''' on ' || {SeasonName} AS description,
            '{AuditSubjectTypes.User}' AS target_type, h."UserId" AS target_id
        FROM seated h
        JOIN role_definitions r ON r."Id" = h."RoleId"
        JOIN camp_seasons s ON s."Id" = r."OwnerId"
        JOIN camps c ON c."Id" = s."CampId"
        """;

    private static readonly string GrowRoles = $"""
        UPDATE role_definitions r
        SET "SlotCount" = n.slots,
            "Priorities" = r."Priorities" || repeat(',{nameof(SlotPriority.None)}', n.slots - r."SlotCount"),
            "UpdatedAt" = now()
        FROM (SELECT a."RoleId" AS role_id, max(a."Slot") + 1 AS slots FROM role_assignments a GROUP BY a."RoleId") n
        WHERE n.role_id = r."Id" AND n.slots > r."SlotCount" AND r."OwnerKind" = '{SeasonKind}'
        """;

    private const string DeleteAssignments = $"""
        DELETE FROM camp_role_assignments WHERE "Id" IN (SELECT a."Id" {FromAssignments})
        """;

    internal static readonly Handover Handover = new(Key, "Roles",
        "Move camp season roles from Camps to roles of the season",
        "CampSeasonRoles' reading of holders not moved yet, Camps' panel of them, and its unassigning",
        $"""
        SELECT a."CampSeasonId" AS "Season id", c."Slug" AS "Camp", s."Name" AS "Season", d."Name" AS "Role", m."UserId" AS "Holder"
        {FromAssignments}
        JOIN camp_seasons s ON s."Id" = a."CampSeasonId"
        JOIN camps c ON c."Id" = s."CampId"
        ORDER BY c."Slug", a."CampSeasonId", d."Name", m."UserId"
        """,
        [FindHolders, CreateRoles, SeatHolders, GrowRoles, DeleteAssignments],
        [RolesAuditActions.RoleCreated, RolesAuditActions.HolderAdded],
        [
            // Until then role_assignments is Auth's table.
            new MigrationStep("Auth", "20261113002711_RenameRoleAssignmentsToAuthPrefix"),
            new MigrationStep("Roles", "20261217123908_AddRoleGoogleGroup"),
            new MigrationStep("Camps", "20261229122643_AddCampRoleSizeSteps"),
            new MigrationStep("Users", "20261227121213_DropUsersGoogleEmail"),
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
