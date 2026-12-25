using Humans.Base.Interfaces;
using Humans.Grants.Services;

namespace Humans.Grants.Data;

/// <summary>
/// Gives each grant program without an event id the live event closest to its year: with one event, that one. Start-up
/// runs it, before the year is dropped.
/// </summary>
internal static class EventIdsHandover
{
    internal const string Key = "grants.event-ids";

    // Reads Settings' events table: the one cross-section read the copy needs.
    private const string Targets = """
        WITH target AS (
            SELECT p."Id", p."Name", p."Year", y."Id" AS event_id, y."EventName"
            FROM grant_programs p
            CROSS JOIN LATERAL (
                SELECT e."Id", e."EventName"
                FROM settings_events e
                WHERE e."Status" <> 'Deleted'
                ORDER BY abs(e."Year" - p."Year"), e."GateOpeningDate", e."Id"
                LIMIT 1) y
            WHERE p."EventSettingsId" IS NULL)
        """;

    internal static readonly Handover Handover = new(Key, "Grants",
        "Give every grant program its event",
        "Nothing: start-up runs it on every deployment",
        $"""
        {Targets}
        SELECT "Id" AS "Program id", "Name" AS "Program", "Year", "EventName" AS "Event"
        FROM target
        ORDER BY "Year", "Program id"
        """,
        [
            $"""
            {Targets},
            changed AS (
                UPDATE grant_programs p SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE p."Id" = t."Id"
                RETURNING p."Id", t."Year", t."EventName")
            SELECT '{GrantsAuditActions.GrantProgramEventStamped.Name}' AS action,
                '{GrantsAuditSubjectTypes.Program}' AS subject_type, "Id" AS subject_id,
                'Filed ' || "Year" || ' under ' || "EventName" AS description
            FROM changed
            """,
        ],
        [GrantsAuditActions.GrantProgramEventStamped],
        [
            new MigrationStep("Grants", "20261029220940_AddGrantProgramEventIds"),
            new MigrationStep("Settings", "20261112195820_RenameTablesToSectionPrefix"),
        ])
    {
        Before = new MigrationStep("Grants", "20261223122424_RequireGrantProgramEventDropYear"),
        Retired = true,
    };
}
