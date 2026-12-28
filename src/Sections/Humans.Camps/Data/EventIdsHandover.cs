namespace Humans.Camps.Data;

/// <summary>
/// Gives each camp season without an event id the live event closest to its year: with one event, that one. Start-up
/// runs it, before the year is dropped.
/// </summary>
internal static class EventIdsHandover
{
    internal const string Key = "camps.event-ids";

    // Reads Settings' events table: the one cross-section read the copy needs.
    private const string Targets = """
        WITH target AS (
            SELECT s."Id", s."Name", s."Year", y."Id" AS event_id, y."EventName"
            FROM camp_seasons s
            CROSS JOIN LATERAL (
                SELECT e."Id", e."EventName"
                FROM settings_events e
                WHERE e."Status" <> 'Deleted'
                ORDER BY abs(e."Year" - s."Year"), e."GateOpeningDate", e."Id"
                LIMIT 1) y
            WHERE s."EventSettingsId" IS NULL)
        """;

    internal static readonly Handover Handover = new(Key, "Camps",
        "Give every camp season its event",
        "Nothing: start-up runs it on every deployment",
        $"""
        {Targets}
        SELECT "Id" AS "Season id", "Name" AS "Camp", "Year", "EventName" AS "Event"
        FROM target
        ORDER BY "Year", "Season id"
        """,
        [
            $"""
            {Targets},
            changed AS (
                UPDATE camp_seasons s SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE s."Id" = t."Id"
                RETURNING s."Id", t."Year", t."EventName")
            SELECT '{CampsAuditActions.CampSeasonEventStamped.Name}' AS action,
                '{nameof(CampSeason)}' AS subject_type, "Id" AS subject_id,
                'Filed ' || "Year" || ' under ' || "EventName" AS description
            FROM changed
            """,
        ],
        [CampsAuditActions.CampSeasonEventStamped],
        [
            new MigrationStep("Camps", "20261029213715_AddCampEventIds"),
            new MigrationStep("Settings", "20261112195820_RenameTablesToSectionPrefix"),
        ])
    {
        Before = new MigrationStep("Camps", "20261223125756_RequireCampSeasonEventDropYear"),
        Retired = true,
    };
}
