using Humans.Base.Interfaces;

namespace Humans.Budget.Data;

/// <summary>
/// Links each budget year made before the link existed to its event: the live event its typed platform event id names,
/// else the earliest live event of the year in its label ("2026", "DEMO-2026", "2027-A"). A year neither finds is
/// left for Finance Admin to link on /Budget/Admin/Years.
/// </summary>
internal static class YearEventHandover
{
    internal const string Key = "budget.year-event";

    // Reads Settings' events table: the one cross-section read the copy needs.
    private const string Targets = """
        WITH target AS (
            SELECT b."Id", b."Name", b."Year", e."Id" AS event_id, e."EventName"
            FROM budget_years b
            CROSS JOIN LATERAL (
                SELECT s."Id", s."EventName"
                FROM settings_events s
                WHERE s."Status" <> 'Deleted'
                  AND (s."Id"::text = lower(b."PlatformEventId")
                    OR s."Year"::text = substring(b."Year" from '20[0-9][0-9]'))
                ORDER BY (s."Id"::text = lower(coalesce(b."PlatformEventId", ''))) DESC, s."GateOpeningDate", s."Id"
                LIMIT 1) e
            WHERE b."EventSettingsId" IS NULL)
        """;

    internal static readonly Handover Handover = new(Key, "Budget",
        "Link every budget year to its event",
        "Nothing: start-up then runs it on every other deployment",
        $"""
        {Targets}
        SELECT "Name" AS "Budget year", "Year" AS "Label", "EventName" AS "Event", "Id" AS "Id"
        FROM target
        ORDER BY "Year", "Id"
        """,
        [
            $"""
            {Targets},
            changed AS (
                UPDATE budget_years b SET "EventSettingsId" = t.event_id
                FROM target t
                WHERE b."Id" = t."Id"
                RETURNING b."Id", b."Name", t."EventName")
            SELECT '{BudgetAuditActions.BudgetChanged.Name}' AS action,
                'BudgetYear' AS subject_type, "Id" AS subject_id,
                'Linked budget year ''' || "Name" || ''' to ' || "EventName" AS description,
                'BudgetYear' AS target_type, "Id" AS target_id
            FROM changed
            """,
        ],
        [BudgetAuditActions.BudgetChanged],
        [
            new MigrationStep("Budget", "20261223182752_BudgetYearEventSettingsId"),
            new MigrationStep("Settings", "20261112195820_RenameTablesToSectionPrefix"),
        ]);
}
