using Humans.Base.Interfaces;
using Humans.Containers.Services;

namespace Humans.Containers.Data;

/// <summary>
/// Gives each placement without an event id the live event closest to its year: with one event, that one. Start-up runs
/// it, before the year is dropped.
/// </summary>
internal static class EventIdsHandover
{
    internal const string Key = "containers.event-ids";

    // Reads Settings' events table: the one cross-section read the copy needs.
    private const string Targets = """
        WITH target AS (
            SELECT p."ContainerId", p."Year", y."Id" AS event_id, y."EventName"
            FROM container_placements p
            CROSS JOIN LATERAL (
                SELECT e."Id", e."EventName"
                FROM settings_events e
                WHERE e."Status" <> 'Deleted'
                ORDER BY abs(e."Year" - p."Year"), e."GateOpeningDate", e."Id"
                LIMIT 1) y
            WHERE p."EventSettingsId" IS NULL)
        """;

    internal static readonly Handover Handover = new(Key, "Containers",
        "Give every container placement its event",
        "Nothing: start-up runs it on every other deployment",
        $"""
        {Targets}
        SELECT "ContainerId" AS "Container", "Year", "EventName" AS "Event", event_id AS "Event id"
        FROM target
        ORDER BY "Year", "ContainerId"
        """,
        [
            $"""
            {Targets},
            changed AS (
                UPDATE container_placements p SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE p."ContainerId" = t."ContainerId" AND p."Year" = t."Year"
                RETURNING p."ContainerId", p."Year", t."EventName")
            SELECT '{ContainersAuditActions.ContainerPlacementEventStamped.Name}' AS action,
                '{ContainersAuditSubjectTypes.ContainerPlacement}' AS subject_type, "ContainerId" AS subject_id,
                'Placement of ' || "Year" || ' given the event ' || "EventName" AS description,
                '{ContainersAuditSubjectTypes.Container}' AS target_type, "ContainerId" AS target_id
            FROM changed
            """,
        ],
        [ContainersAuditActions.ContainerPlacementEventStamped],
        [
            new MigrationStep("Containers", "20261205141918_ContainerPlacementEventId"),
            new MigrationStep("Settings", "20261112195820_RenameTablesToSectionPrefix"),
        ])
    {
        Before = new MigrationStep("Containers", "20261223122421_RequirePlacementEventDropYear"),
        Retired = true,
    };
}
