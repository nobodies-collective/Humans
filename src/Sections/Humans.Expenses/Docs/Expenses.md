<!-- freshness:triggers
  src/Sections/Humans.Expenses/**
  src/Sections/Humans.Finance.Contracts/**
  src/Sections/Humans.Users/Controllers/UsersAdminController.cs
  src/Sections/Humans.Backdoor/Controllers/BackdoorFinanceController.cs
  src/Sections/Humans.Holded/Contracts/**
-->
<!-- freshness:flag-on-change
  Expense lifecycle, IBAN access rules, Holded sync, and resource-based authorization — review when Expenses services/entities/controllers/auth handlers change.
-->

# Expenses

## Purpose

Expenses gets members their money back. A member who paid for something, or who invoices the association, files a report with the paperwork. Someone who knows the spending vouches for it, Finance decides, and the approved amount is booked in Holded as money the association owes that member.

**What good looks like.** A member can file a report without knowing any bookkeeping, always sees where it stands, and is told why if a line is refused. Finance decides with the receipts in view. Everything approved reaches Holded once, with its paperwork, and what we say we owe matches the books.

**Deliberate choices.** Humans never marks a report as paid; Holded's books say that. A coordinator's endorsement is expected but never holds up Finance. One bad line can be declined without sending the whole report back. A finance admin may do the paperwork for a member, but the report stays the member's.

**Out of scope.** Making the payment and holding members' IBANs (Finance), deciding budgets (Budget), promising money before it is spent (Preapprovals), company cards (Pleo).

## Invariants

- **Expenses-1.** A report pays its accepted total, or its cap if that is lower.
- **Expenses-6.** Humans keeps no paid flag on a report; the member's Holded account shows whether they were paid.
- **Expenses-7.** A report belongs to, and pays, the member it was filed for, whoever files it.
- **Expenses-15.** A reviewer may decide on their own report; a report endorsed by its own submitter is marked self-endorsed.
- **Expenses-28.** A report's expense account decides its budget category and year.
- **Expenses-30.** Each line that is paid is booked in Holded once, with its file.
- **Expenses-33.** A pre-approved report pays at most its pre-approval's amount; a reviewer can lower that, never raise it.
- **Expenses-34.** A report can claim only an open pre-approval of the member it was filed for.
- **Expenses-35.** A pre-approved report is booked to the program's account, outside the budget.
- **Expenses-20.** Every line has its receipt, or says why there is none.
- **Expenses-23.** A single line can be declined, always with a reason, without sending the report back.
- **Expenses-21.** A coordinator's endorsement is expected but never holds up Finance.
- **Expenses-18.** An approved report is final.
- **Expenses-36.** A member's connected app prepares only that member's own draft, and never submits it.

## Actors & Roles

"First reviewer" means the coordinator of the report's budget category or, for a report filed against a pre-approval, a named manager of that pre-approval's program. "Finance admin" means Finance Admin or Admin.

| Actor | Capabilities |
|-------|--------------|
| Any member | File a report, see their own, edit it while Draft, submit it, withdraw it before approval, set their own IBAN |
| A member's connected app | See the member's own reports; create and fill in their own Draft, receipts included |
| First reviewer | See the reports they review. While Submitted: endorse, reject, set or lower the cap, decline a line or undo a decline |
| Finance Admin, Admin | See every report, and do all a first reviewer can on any of them. Until approval: approve or reject, decline a line, change the account when approving, add a no-receipt line. Always: retry a failed booking, and link a member to their Holded creditor account |
| Finance Admin, Admin, for another member | File, edit and submit the report, and set the member's IBAN |
| Board | The count and requested total of all reports, without the reports |
| Admin | Reveal a member's full IBAN, on Finance's page |

A budget coordinator reviews through the `Expenses.Manage` permission on the category's team or a team above it. The rules per action are in [`authorization.md`](authorization.md).

## Concepts

- **Report**: one request for money, made of lines, filed for one member.
- **Receipt line**: something the member paid for, with its receipt.
- **Invoice line**: an invoice the member sent to the association, for members who work as contractors.
- **Proof row**: a receipt behind an invoice line, there for the reviewers. Its amounts need not add up to the invoice, because of VAT and fees.
- **No-receipt line**: a cost with no receipt at all, added by a finance admin, with the reason.
- **Travel line**: an old mileage or per-diem line. New ones cannot be made.
- **Cap**: the most a report may pay, set by a reviewer or by a pre-approval.
- **Accepted total** and **payable**: the total without declined lines, and that total limited by the cap. Receipts of €500, a €50 line declined and a €400 cap give an accepted total of €450 and a payable of €400.

## Triggers

None.

## Architecture

**Owning services:** `ExpenseReportService` (reports, lines, files, reads), `ExpenseReviewService` (decisions), `ExpenseReportBackgroundProcessor` (Holded push), `ExpenseHoldedBookingService` (bookings, for Finance)
**Owned tables:** `expense_reports`, `expense_lines`, `expense_attachments`, `expense_holded_outbox_events`
**Caching:** none; reports are personal, change often and are read rarely.

| Public interface | For |
|---|---|
| `IExpenseReportService` | Reading reports, files and the review queue as the signed-in caller |
| `IExpenseHoldedBookingService` | Finance's duplicate check and reconciliation. Separate, because Expenses already depends on Finance |

What the code does on purpose, and a change could easily break:

- **Holded has no test company.** A test host must never carry its key.
- **Without a Holded key nothing is sent.** Every call would fail for good and write off the whole queue.
- **A push that has started ignores cancellation.** Losing a document's id would book it twice on retry.
- **Finance matches documents by their exact text**: `ER: ` plus the line's description. Changing it breaks the duplicate check.
- **A temporary failure is retried with growing waits, ten times at most.** After that, or on a permanent error, a finance admin has to retry it.
- **One report changes state at a time**, so two reports cannot claim the same pre-approval.
- **A file is deleted only once the database shows nothing uses it**, also after a failed save.
- **The edit window is checked in the service, not the repository**, because it differs for the submitter and a finance admin.
- **The MCP tool checks own-and-Draft itself.** The service would let a finance admin edit other and submitted reports; through an app that reach is closed.
- **The member's Holded statement is shown as Holded has it.** Mixing in our own reports makes it impossible to reconcile.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Drafts through MCP](features/mcp-drafts.md): what a connected app can prepare
