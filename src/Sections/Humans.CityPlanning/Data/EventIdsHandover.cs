using Humans.Base.Interfaces;
using Humans.CityPlanning.Domain;

namespace Humans.CityPlanning.Data;

/// <summary>
/// Gives each settings row without an event id the live event closest to its year: with one event, that one. Start-up runs
/// it, before the year is dropped.
/// </summary>
internal static class EventIdsHandover
{
    internal const string Key = "city-planning.event-ids";

    // Reads Settings' events table: the one cross-section read the copy needs.
    private const string Targets = """
        WITH target AS (
            SELECT s."Id", s."Year", y."Id" AS event_id, y."EventName"
            FROM city_settings s
            CROSS JOIN LATERAL (
                SELECT e."Id", e."EventName"
                FROM settings_events e
                WHERE e."Status" <> 'Deleted'
                ORDER BY abs(e."Year" - s."Year"), e."GateOpeningDate", e."Id"
                LIMIT 1) y
            WHERE s."EventSettingsId" IS NULL)
        """;

    internal static readonly Handover Handover = new(Key, "City Planning",
        "Give every city planning settings row its event",
        "Nothing: start-up runs it on every other deployment",
        $"""
        {Targets}
        SELECT "Id" AS "Row", "Year", "EventName" AS "Event", event_id AS "Event id"
        FROM target
        ORDER BY "Year", "Id"
        """,
        [
            $"""
            {Targets},
            changed AS (
                UPDATE city_settings s SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE s."Id" = t."Id"
                RETURNING s."Id", s."Year", t."EventName")
            SELECT '{CityPlanningAuditActions.CityPlanningSettingsEventStamped.Name}' AS action,
                '{nameof(CityPlanningSettings)}' AS subject_type, "Id" AS subject_id,
                'Settings row of ' || "Year" || ' given the event ' || "EventName" AS description
            FROM changed
            """,
        ],
        [CityPlanningAuditActions.CityPlanningSettingsEventStamped],
        [
            new MigrationStep("CityPlanning", "20261220205045_DropCityPlanningRegistrationInfo"),
            new MigrationStep("Settings", "20261112195820_RenameTablesToSectionPrefix"),
        ])
    {
        Before = new MigrationStep("CityPlanning", "20261223122421_RequireCityPlanningEventDropYear"),
        Retired = true,
    };
}
