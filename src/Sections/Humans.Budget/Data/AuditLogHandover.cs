using Humans.Base.Interfaces;
using Humans.Budget.Domain;
using Humans.Budget.Services;

namespace Humans.Budget.Data;

/// <summary>
/// Copies Budget's old change log onto the audit log's temporary side, keeping each row's id, time and actor. A
/// handover, so every deployment gets it at start-up before the old table is dropped by its <see cref="Handover.Before"/>.
/// Rows past the retention period come along too: the daily clean-up deletes and counts them like any other.
/// </summary>
internal static class AuditLogHandover
{
    internal const string Key = "budget.audit-log-to-audit";

    internal static readonly Handover Handover = new(Key, "Budget",
        "Copy the budget change log into the audit log's temporary side",
        "Nothing: start-up runs it on every other deployment",
        """
        SELECT b."OccurredAt" AS "When", b."EntityType" AS "Entity", b."Description"
        FROM budget_audit_logs b
        WHERE NOT EXISTS (SELECT 1 FROM audit_log_temporary_entries a WHERE a."Id" = b."Id")
        ORDER BY b."OccurredAt", b."Id"
        """,
        [
            $"""
            WITH copied AS (
                INSERT INTO audit_log_temporary_entries ("Id", "Action", "SubjectType", "SubjectId", "Description",
                    "OccurredAt", "ActorUserId", "JobName", "TargetId", "TargetType")
                SELECT b."Id", '{BudgetAuditActions.BudgetChanged.Name}', b."EntityType", b."EntityId", b."Description",
                    b."OccurredAt", b."ActorUserId",
                    CASE WHEN b."ActorUserId" IS NULL THEN '{BudgetService.TicketingSyncJobName}' END,
                    b."BudgetYearId", '{nameof(BudgetYear)}'
                FROM budget_audit_logs b
                ON CONFLICT ("Id") DO NOTHING
                RETURNING "TargetId")
            SELECT '{BudgetAuditActions.BudgetAuditLogCopied.Name}' AS action, '{nameof(BudgetYear)}' AS subject_type,
                "TargetId" AS subject_id,
                'Copied ' || count(*) || ' budget change entries into the audit log' AS description
            FROM copied
            GROUP BY "TargetId"
            """,
        ],
        [BudgetAuditActions.BudgetAuditLogCopied],
        [
            new MigrationStep("AuditLog", "20261127005730_SubjectTargetJobName"),
            new MigrationStep("Budget", "20261124142628_BudgetChangeEntityName"),
        ])
    {
        Before = new MigrationStep("Budget", "20261219204022_DropBudgetAuditLogs"),
        Retired = true,
    };
}
