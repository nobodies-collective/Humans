using Humans.Audit.Contracts;
using Humans.Base.Interfaces;
using Humans.Roles.Contracts;
using Humans.Roles.Services;

namespace Humans.Roles.Data;

/// <summary>
/// Moves each active team's old roles and their holders into Roles, deleting the old rows as each role lands. System
/// and inactive teams own no roles here; Teams clears theirs with <c>teams.remove-leftover-roles</c>.
/// </summary>
/// <remarks>
/// <para>
/// Nobody is there to settle a clash when start-up runs this, so nothing is refused. An old role joins the role already
/// here with the same name and the same visibility, and an old coordinator role joins the team's coordinator role, of
/// which there is only one. Any other role whose name or link is taken keeps its own row and gets part of its id
/// appended.
/// </para>
/// <para>
/// Former members and deleted accounts are not seated; a merged account is seated as its survivor.
/// </para>
/// </remarks>
internal static class TeamRolesHandover
{
    internal const string Key = "teams.move-roles";

    // Humans.Teams.Contracts.TeamOwner.Kind, stored on every role; that project is out of reach from here.
    private const string TeamKind = "Team";

    private const string FromMovableTeams = """
        FROM team_role_definitions d
        JOIN teams t ON t."Id" = d."TeamId" AND t."IsActive" AND t."SystemTeamType" = 'None'
        """;

    /// <summary>One priority per slot, the missing ones None.</summary>
    private static string Priorities(string priorities, string slots) =>
        $"""
        array_to_string((string_to_array({priorities}, ',')
            || array_fill('{nameof(SlotPriority.None)}'::text, ARRAY[{slots}]))[1:{slots}], ',')
        """;

    private const string FindHolders = """
        CREATE TEMP TABLE moving_holders ON COMMIT DROP AS
        WITH RECURSIVE survivor (member_id, user_id, hops) AS (
            SELECT u."Id", u."Id", 0 FROM users u
            UNION ALL
            SELECT s.member_id, u."MergedToUserId", s.hops + 1
            FROM survivor s
            JOIN users u ON u."Id" = s.user_id
            WHERE u."MergedToUserId" IS NOT NULL AND s.hops < 20)
        SELECT DISTINCT ON (a."TeamRoleDefinitionId", u."Id") a."TeamRoleDefinitionId" AS definition_id,
            u."Id" AS user_id, a."SlotIndex" AS slot, a."AssignedAt" AS assigned_at
        FROM team_role_assignments a
        JOIN team_members m ON m."Id" = a."TeamMemberId" AND m."LeftAt" IS NULL
        JOIN survivor s ON s.member_id = m."UserId"
        JOIN users u ON u."Id" = s.user_id AND u."State" NOT IN ('Deleted', 'Merged')
        ORDER BY a."TeamRoleDefinitionId", u."Id", a."SlotIndex"
        """;

    // landed: an earlier version saved the role here and stopped before deleting the old rows. Its holders may have
    // changed here since, so they are not seated again.
    private const string PlanRoles = $"""
        CREATE TEMP TABLE moving_roles ON COMMIT DROP AS
        WITH old AS (
            SELECT d."Id" AS id, d."TeamId" AS team_id, t."Name" AS team,
                regexp_replace(d."Name", '^\s+|\s+$', '', 'g') AS name, d."IsManagement" AS is_coordinator,
                d."IsPublic" AS is_public,
                first_value(d."Id") OVER (PARTITION BY d."TeamId", d."IsManagement"
                    ORDER BY d."SortOrder", d."Name", d."Id") AS first_id,
                EXISTS (SELECT 1 FROM role_definitions r WHERE r."Id" = d."Id") AS landed
            {FromMovableTeams}),
        matched AS (
            SELECT o.*, btrim(regexp_replace(lower(o.name), '[^a-z0-9]+', '-', 'g'), '-') AS slug,
                CASE
                    WHEN o.landed THEN o.id
                    WHEN o.is_coordinator THEN coalesce(
                        (SELECT r."Id" FROM role_definitions r
                            WHERE r."OwnerKind" = '{TeamKind}' AND r."OwnerId" = o.team_id AND r."IsCoordinator" LIMIT 1),
                        o.first_id)
                    ELSE coalesce(
                        (SELECT r."Id" FROM role_definitions r
                            WHERE r."OwnerKind" = '{TeamKind}' AND r."OwnerId" = o.team_id AND NOT r."IsCoordinator"
                                AND lower(r."Name") = lower(o.name) AND r."IsPublic" = o.is_public LIMIT 1),
                        o.id)
                END AS role_id
            FROM old o),
        clashes AS (
            SELECT m.*, m.role_id = m.id AND NOT m.landed AS is_new,
                m.slug = ''
                    OR row_number() OVER (PARTITION BY m.team_id, m.role_id = m.id AND NOT m.landed, m.slug ORDER BY m.id) > 1
                    OR EXISTS (SELECT 1 FROM role_definitions r
                        WHERE r."OwnerKind" = '{TeamKind}' AND r."OwnerId" = m.team_id
                            AND m.slug IN (r."Slug", r."CustomSlug")) AS slug_taken,
                row_number() OVER (PARTITION BY m.team_id, m.role_id = m.id AND NOT m.landed, lower(m.name) ORDER BY m.id) > 1
                    OR EXISTS (SELECT 1 FROM role_definitions r
                        WHERE r."OwnerKind" = '{TeamKind}' AND r."OwnerId" = m.team_id
                            AND lower(r."Name") = lower(m.name)) AS name_taken
            FROM matched m)
        SELECT c.id, c.team_id, c.team, c.name AS old_name, c.role_id, c.is_new, c.landed,
            CASE WHEN c.name_taken THEN left(c.name, 89) || ' (' || left(c.id::text, 8) || ')' ELSE c.name END AS name,
            CASE WHEN c.slug_taken THEN btrim(left(c.slug, 91) || '-' || left(c.id::text, 8), '-') ELSE c.slug END AS slug
        FROM clashes c
        """;

    private static readonly string CreateRoles = $"""
        WITH sized AS (
            SELECT m.*, greatest(d."SlotCount", 1,
                (SELECT max(h.slot) + 1 FROM moving_holders h WHERE h.definition_id = m.id)) AS slots
            FROM moving_roles m
            JOIN team_role_definitions d ON d."Id" = m.id
            WHERE m.is_new),
        created AS (
            INSERT INTO role_definitions ("Id", "OwnerKind", "OwnerId", "Name", "Slug", "Description", "SlotCount",
                "Priorities", "SortOrder", "Period", "EstimatedHours", "IsPublic", "IsCoordinator", "PermissionKeys",
                "CreatedAt", "UpdatedAt")
            SELECT s.id, '{TeamKind}', s.team_id, s.name, s.slug,
                CASE WHEN d."Description" ~ '\S' THEN d."Description" END, s.slots,
                {Priorities("d.\"Priorities\"", "s.slots")},
                d."SortOrder", d."Period", d."EstimatedHours", d."IsPublic", d."IsManagement", '', now(), now()
            FROM sized s
            JOIN team_role_definitions d ON d."Id" = s.id
            RETURNING "Id")
        SELECT '{RolesAuditActions.RoleCreated.Name}' AS action, '{RoleService.AuditSubjectType}' AS subject_type,
            m.id AS subject_id,
            'Role ''' || m.name || ''' moved to Roles on ' || m.team || ' from its team''s old roles' AS description,
            '{TeamKind}' AS target_type, m.team_id AS target_id
        FROM created c
        JOIN moving_roles m ON m.id = c."Id"
        """;

    private static readonly string AuditSeated = $"""
        SELECT '{RolesAuditActions.HolderAdded.Name}' AS action, '{RoleService.AuditSubjectType}' AS subject_type,
            r."Id" AS subject_id,
            'Moved into role ''' || coalesce(m.name, r."Name") || ''' from its team''s old roles' AS description,
            '{AuditSubjectTypes.User}' AS target_type, s."UserId" AS target_id
        FROM seated s
        LEFT JOIN role_definitions r ON r."Id" = s."RoleId"
        LEFT JOIN moving_roles m ON m.id = s."RoleId"
        """;

    private static readonly string SeatInNewRoles = $"""
        WITH seated AS (
            INSERT INTO role_assignments ("Id", "RoleId", "UserId", "Slot", "AssignedAt")
            SELECT gen_random_uuid(), m.id, h.user_id, h.slot, h.assigned_at
            FROM moving_holders h
            JOIN moving_roles m ON m.id = h.definition_id AND m.is_new
            RETURNING "RoleId", "UserId")
        {AuditSeated}
        """;

    private static readonly string SeatInExistingRoles = $"""
        WITH joining AS (
            SELECT DISTINCT ON (m.role_id, h.user_id) m.role_id, h.user_id, h.assigned_at
            FROM moving_holders h
            JOIN moving_roles m ON m.id = h.definition_id AND NOT m.is_new AND NOT m.landed
            WHERE NOT EXISTS (SELECT 1 FROM role_assignments a WHERE a."RoleId" = m.role_id AND a."UserId" = h.user_id)
            ORDER BY m.role_id, h.user_id, h.assigned_at),
        queued AS (
            SELECT j.*, row_number() OVER (PARTITION BY j.role_id ORDER BY j.assigned_at, j.user_id) AS place
            FROM joining j),
        free AS (
            SELECT r."Id" AS role_id, slot, row_number() OVER (PARTITION BY r."Id" ORDER BY slot) AS place
            FROM role_definitions r
            JOIN (SELECT q.role_id, count(*)::int AS joiners FROM queued q GROUP BY q.role_id) n ON n.role_id = r."Id"
            CROSS JOIN LATERAL generate_series(0, r."SlotCount" + n.joiners - 1) AS slot
            WHERE NOT EXISTS (SELECT 1 FROM role_assignments a WHERE a."RoleId" = r."Id" AND a."Slot" = slot)),
        seated AS (
            INSERT INTO role_assignments ("Id", "RoleId", "UserId", "Slot", "AssignedAt")
            SELECT gen_random_uuid(), q.role_id, q.user_id, f.slot, q.assigned_at
            FROM queued q
            JOIN free f ON f.role_id = q.role_id AND f.place = q.place
            RETURNING "RoleId", "UserId")
        {AuditSeated}
        """;

    private static readonly string GrowExistingRoles = $"""
        UPDATE role_definitions r
        SET "SlotCount" = n.slots, "Priorities" = {Priorities("r.\"Priorities\"", "n.slots")}, "UpdatedAt" = now()
        FROM (SELECT a."RoleId" AS role_id, max(a."Slot") + 1 AS slots FROM role_assignments a GROUP BY a."RoleId") n
        WHERE n.role_id = r."Id" AND n.slots > r."SlotCount"
            AND r."Id" IN (SELECT m.role_id FROM moving_roles m)
        """;

    // A role created above already has its own entry, which records the move.
    private static readonly string DeleteOldRoles = $"""
        WITH gone AS (
            DELETE FROM team_role_definitions d USING moving_roles m WHERE d."Id" = m.id
            RETURNING m.id)
        SELECT '{RolesAuditActions.RoleUpdated.Name}' AS action, '{RoleService.AuditSubjectType}' AS subject_type,
            m.role_id AS subject_id,
            'Took over the old role ''' || m.old_name || ''' of ' || m.team || ', which is deleted' AS description,
            '{TeamKind}' AS target_type, m.team_id AS target_id
        FROM gone g
        JOIN moving_roles m ON m.id = g.id
        WHERE NOT m.is_new
        """;

    internal static readonly Handover Handover = new(Key, "Roles",
        "Move each active team's old roles and their holders to Roles, deleting the old rows",
        "The old team role tables, in their drop PR",
        $"""
        SELECT t."Name" AS "Team", d."Name" AS "Role",
            (SELECT count(*) FROM team_role_assignments a WHERE a."TeamRoleDefinitionId" = d."Id") AS "Filled slots"
        {FromMovableTeams}
        ORDER BY t."Name", d."SortOrder", d."Name"
        """,
        [
            FindHolders, PlanRoles, CreateRoles, SeatInNewRoles, SeatInExistingRoles, GrowExistingRoles, DeleteOldRoles,
        ],
        [RolesAuditActions.RoleCreated, RolesAuditActions.HolderAdded, RolesAuditActions.RoleUpdated],
        [
            // Until then role_assignments is Auth's table.
            new MigrationStep("Auth", "20261113002711_RenameRoleAssignmentsToAuthPrefix"),
            new MigrationStep("Roles", "20261217123908_AddRoleGoogleGroup"),
            new MigrationStep("Teams", "20260811151411_BaselineTeams"),
            new MigrationStep("Users", "20261231032306_DropUsersLegacyEmailColumns"),
        ])
    {
        // Until it has run, a deleted account can still look like a live one here.
        AfterHandover = "users.tombstone-state",
        Before = new MigrationStep("Teams", "20261220210655_DropLegacyTeamRoles"),
        Retired = true,
    };
}
