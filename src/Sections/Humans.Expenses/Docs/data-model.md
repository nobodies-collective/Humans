<!-- freshness:triggers
  src/Sections/Humans.Expenses/Domain/**
  src/Sections/Humans.Expenses/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Expenses owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Expenses data model

The rules are in [Expenses.md](Expenses.md).

## ExpenseReport

**Table:** `expense_reports`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| SubmitterUserId | Guid | FK → Users (cross-domain, scalar only) |
| HoldedAccountNumber | int | The Holded expense account the report books to; `0` only on rows older than the column |
| HoldedAccountId | string? | Holded's id for that account |
| BudgetCategoryId | Guid? | FK → Budget.BudgetCategory (scalar only). Follows from the account; null when the account is not a budget category |
| BudgetYearId | Guid? | FK → Budget.BudgetYear (scalar only). Null whenever `BudgetCategoryId` is |
| PreapprovalGrantId | Guid? | FK → Preapprovals.Grant (scalar only). A pre-approved report has no category or year |
| Status | ExpenseReportStatus | see enum below |
| Note | string? | The submitter's **Subject**; never sent to Holded |
| PayeeName | string(513) | Legal name, copied at submit |
| PayeeIban | string | Copied at submit |
| Total | decimal | The accepted total |
| MaxAmount | decimal? | The cap; null = uncapped |
| SubmittedAt | Instant? | |
| CoordinatorEndorsedByUserId | Guid? | scalar FK |
| CoordinatorEndorsedAt | Instant? | |
| ApprovedByUserId | Guid? | scalar FK |
| ApprovedAt | Instant? | |
| HoldedDocId | string? | Only on old reports pushed as a single document |
| HoldedContactId | string? | The submitter's Holded contact |
| HoldedSupplierAccountNum | int? | The submitter's creditor account, 40000000–41999999 |
| LastRejectionReason / LastRejectedByUserId / LastRejectedAt | — | last rejection details |
| CreatedAt / UpdatedAt | Instant | |

**Aggregate-local navs:** `ExpenseReport.Lines` (includes `ExpenseLine.Attachment`).

## ExpenseLine

**Table:** `expense_lines`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ExpenseReportId | Guid | FK → expense_reports |
| Description | string | |
| Amount | decimal | |
| LineType | ExpenseLineType | Receipt \| Mileage \| PerDiem \| Invoice \| NoReceipt; default Receipt |
| AttachmentId | Guid? | FK → expense_attachments |
| ParentLineId | Guid? | Self-FK; set on a proof row, pointing at its invoice line |
| SortOrder | int | |
| HoldedDocId | string? | The purchase document this line was booked to |
| NoReceiptReason | string? | Only on no-receipt lines (≤1000 chars) |
| DeclinedAt | Instant? | Null while accepted; the declined flag is derived from it |
| DeclinedReason | string? | ≤1000 chars |
| DeclinedByUserId | Guid? | Scalar FK; never shown to the submitter |

## ExpenseAttachment

**Table:** `expense_attachments`

Metadata only. The file is on disk under `uploads/expense-attachments/{Id}{Extension}`.

## HoldedExpenseOutboxEvent

**Table:** `expense_holded_outbox_events`

The queue of Holded pushes. Fields: `EventType`, `RetryCount`, `NextRetryAt`, `FailedPermanently`, `ProcessedAt`, `LastError`. `UpdateIncomingDocTag` events are only logged, because Holded has no way to change the tag.

## ExpenseReportStatus

| Value | Description |
|-------|-------------|
| Draft | Being built; not yet submitted |
| Submitted | Waiting for the first reviewer or Finance |
| CoordinatorEndorsed | The first reviewer has endorsed it; waiting for Finance |
| Approved | Finance has approved it; final |
| Withdrawn | Withdrawn by the submitter; final |
