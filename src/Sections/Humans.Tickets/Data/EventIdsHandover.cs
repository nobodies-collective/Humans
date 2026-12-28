using Humans.Audit.Contracts;
using Humans.Base.Interfaces;

namespace Humans.Tickets.Data;

/// <summary>
/// Gives each participation record without an event id the live event closest to its year: with one event, that one. Start-up runs
/// it, before the year is dropped.
/// </summary>
internal static class EventIdsHandover
{
    internal const string Key = "tickets.event-ids";

    // Reads Settings' events table: the one cross-section read the copy needs.
    private const string Targets = """
        WITH target AS (
            SELECT ep."Id", ep."UserId", ep."Year", y."Id" AS event_id, y."EventName"
            FROM ticket_event_participations ep
            CROSS JOIN LATERAL (
                SELECT e."Id", e."EventName"
                FROM settings_events e
                WHERE e."Status" <> 'Deleted'
                ORDER BY abs(e."Year" - ep."Year"), e."GateOpeningDate", e."Id"
                LIMIT 1) y
            WHERE ep."EventSettingsId" IS NULL)
        """;

    internal static readonly Handover Handover = new(Key, "Tickets",
        "Give every participation record its event",
        "Nothing: start-up runs it on every other deployment",
        $"""
        {Targets}
        SELECT "Id" AS "Record", "UserId" AS "User", "Year", "EventName" AS "Event", event_id AS "Event id"
        FROM target
        ORDER BY "Year", "UserId", "Id"
        """,
        [
            $"""
            {Targets},
            changed AS (
                UPDATE ticket_event_participations ep SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE ep."Id" = t."Id"
                RETURNING ep."UserId", ep."Year", t."EventName")
            SELECT '{TicketsAuditActions.ParticipationEventStamped.Name}' AS action,
                '{AuditSubjectTypes.User}' AS subject_type, "UserId" AS subject_id,
                'Participation of ' || "Year" || ' given the event ' || "EventName" AS description
            FROM changed
            """,
        ],
        [TicketsAuditActions.ParticipationEventStamped],
        [
            new MigrationStep("Tickets", "20261205212818_TicketParticipationEventId"),
            new MigrationStep("Settings", "20261112195820_RenameTablesToSectionPrefix"),
        ])
    {
        Before = new MigrationStep("Tickets", "20261223122425_RequireParticipationEventDropYear"),
        Retired = true,
    };
}
