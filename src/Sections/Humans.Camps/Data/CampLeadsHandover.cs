using Humans.Audit.Contracts;

namespace Humans.Camps.Data;

/// <summary>
/// Moves the Camp Lead role assignments, one per season, to <c>camp_leads</c>, one per camp. Until it has run,
/// <see cref="CampRepository"/> reads both.
/// </summary>
internal static class CampLeadsHandover
{
    internal const string Key = "camps.leads";

    // Every lead is a confirmed member of the season; a row that is not gives no lead, so it stays.
    private const string Leads = """
        WITH leads AS (
            SELECT a."Id", s."CampId", m."UserId", a."AssignedAt", a."AssignedByUserId", c."Slug"
            FROM camp_role_assignments a
            JOIN camp_role_definitions d ON d."Id" = a."CampRoleDefinitionId"
            JOIN camp_members m ON m."Id" = a."CampMemberId"
            JOIN camp_seasons s ON s."Id" = a."CampSeasonId"
            JOIN camps c ON c."Id" = s."CampId"
            WHERE d."SpecialRole" = 'Lead' AND m."Status" = 'Active')
        """;

    internal static readonly Handover Handover = new(Key, "Camps",
        "Move camp leads from the camp's seasons to the camp",
        "The half of CampRepository that reads and removes leads still held on a season",
        $"""
        {Leads}
        SELECT "CampId" AS "Camp id", "Slug" AS "Camp", "UserId" AS "Lead", count(*) AS "Seasons"
        FROM leads
        GROUP BY "CampId", "Slug", "UserId"
        ORDER BY "Slug", "UserId"
        """,
        [
            $"""
            {Leads},
            added AS (
                INSERT INTO camp_leads ("Id", "CampId", "UserId", "AssignedAt", "AssignedByUserId")
                SELECT DISTINCT ON ("CampId", "UserId") gen_random_uuid(), "CampId", "UserId", "AssignedAt", "AssignedByUserId"
                FROM leads
                ORDER BY "CampId", "UserId", "AssignedAt"
                ON CONFLICT ("CampId", "UserId") DO NOTHING),
            removed AS (
                DELETE FROM camp_role_assignments a USING leads l WHERE a."Id" = l."Id"
                RETURNING l."CampId", l."Slug", l."UserId")
            SELECT '{CampsAuditActions.CampRoleAssigned.Name}' AS action,
                '{nameof(Camp)}' AS subject_type, "CampId" AS subject_id,
                'Moved a lead of ' || "Slug" || ' from its seasons to the camp' AS description,
                '{AuditSubjectTypes.User}' AS target_type, "UserId" AS target_id
            FROM removed
            GROUP BY "CampId", "Slug", "UserId"
            """,
        ],
        [CampsAuditActions.CampRoleAssigned],
        [new MigrationStep("Camps", "20261227092243_CampLeads")]);
}
