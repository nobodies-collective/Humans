using Humans.Base.Interfaces;
using Humans.Rideshare.Services;

namespace Humans.Rideshare.Data;

/// <summary>
/// Gives each trip, ride request and settings row without an event id the live event closest to its year: with one
/// event, that one. Start-up runs it, before the years are dropped.
/// </summary>
internal static class EventIdsHandover
{
    internal const string Key = "rideshare.event-ids";

    // Reads Settings' events table: the one cross-section read the copy needs.
    private const string Targets = $"""
        WITH unfiled AS (
            SELECT '{RideshareAuditSubjectTypes.RideshareTrip}' AS kind, "Id", "Year"
            FROM rideshare_trips
            WHERE "EventSettingsId" IS NULL
            UNION ALL
            SELECT '{RideshareAuditSubjectTypes.RideshareRequest}', "Id", "Year"
            FROM rideshare_requests
            WHERE "EventSettingsId" IS NULL
            UNION ALL
            SELECT '{RideshareAuditSubjectTypes.RideshareSettings}', "Id", "Year"
            FROM rideshare_settings
            WHERE "EventSettingsId" IS NULL),
        target AS (
            SELECT u.kind, u."Id", u."Year", y."Id" AS event_id, y."EventName"
            FROM unfiled u
            CROSS JOIN LATERAL (
                SELECT e."Id", e."EventName"
                FROM settings_events e
                WHERE e."Status" <> 'Deleted'
                ORDER BY abs(e."Year" - u."Year"), e."GateOpeningDate", e."Id"
                LIMIT 1) y)
        """;

    internal static readonly Handover Handover = new(Key, "Rideshare",
        "Give every trip, ride request and settings row its event",
        "Nothing: start-up runs it on every deployment",
        $"""
        {Targets}
        SELECT kind AS "Row", "Id", "Year", "EventName" AS "Event"
        FROM target
        ORDER BY "Row", "Year", "Id"
        """,
        [
            $"""
            {Targets},
            trips AS (
                UPDATE rideshare_trips r SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE t.kind = '{RideshareAuditSubjectTypes.RideshareTrip}' AND r."Id" = t."Id"),
            requests AS (
                UPDATE rideshare_requests r SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE t.kind = '{RideshareAuditSubjectTypes.RideshareRequest}' AND r."Id" = t."Id"),
            settings AS (
                UPDATE rideshare_settings r SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE t.kind = '{RideshareAuditSubjectTypes.RideshareSettings}' AND r."Id" = t."Id")
            SELECT '{RideshareAuditActions.RideshareEventStamped.Name}' AS action,
                kind AS subject_type, "Id" AS subject_id,
                'Filed ' || "Year" || ' under ' || "EventName" AS description
            FROM target
            """,
        ],
        [RideshareAuditActions.RideshareEventStamped],
        [
            new MigrationStep("Rideshare", "20261029215834_AddRideshareEventIds"),
            new MigrationStep("Settings", "20261112195820_RenameTablesToSectionPrefix"),
        ])
    {
        Before = new MigrationStep("Rideshare", "20261223122424_RequireRideshareEventDropYear"),
        Retired = true,
    };
}
