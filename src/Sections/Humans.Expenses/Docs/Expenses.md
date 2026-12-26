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

"First reviewer" means the coordinator of the report's budget category or, for a report filed against a pre-approval, a named manager of that pre-approval's program. "Finance admin" means Finance Admin or Admin.

### What gets paid

- **Expenses-1.** A report pays the lower of its accepted total and its cap; without a cap, it pays the accepted total.
- **Expenses-2.** A report's accepted total is the sum of all its expense lines, without the lines a reviewer declined and without proof rows.
- **Expenses-3.** Only a reviewer's decision sets a report's cap, except on a pre-approved report (Expenses-33).
- **Expenses-44.** The amount on the endorse or approve form replaces the report's old cap, except on a pre-approved report (Expenses-33).
- **Expenses-45.** Leaving the amount on the endorse or approve form empty removes the cap, except on a pre-approved report (Expenses-33).
- **Expenses-4.** Rejecting an expense report keeps its spending cap.
- **Expenses-5.** Line amounts and caps are whole cents between €0.01 and €1,000,000; a fraction of a cent is refused, not rounded.
- **Expenses-6.** The member's Holded creditor account shows whether they have been paid, because Humans keeps no paid flag on the report.

### Payee and IBAN

- **Expenses-7.** A report belongs to, and pays, the member it was filed for, whoever files, edits or submits it.
- **Expenses-8.** Submitting copies the member's legal name and IBAN onto the report as a record.
- **Expenses-42.** A reimbursement goes to the IBAN on the member's Holded contact, not to the one on the report (Finance-20).
- **Expenses-9.** Changing the IBAN from a report's own page also updates that report's copy while it is Submitted or CoordinatorEndorsed; no other submitted report changes.
- **Expenses-10.** The IBAN cannot be removed from the page of a report that is Submitted or CoordinatorEndorsed.
- **Expenses-11.** Expenses masks an IBAN in every page, email, log, audit entry, error message and export, with one exception (Expenses-39).
- **Expenses-38.** Expenses sends the full IBAN only to Holded.
- **Expenses-39.** When somebody sets another member's IBAN, the audit entry keeps the full number, so that a mistake can be traced.
- **Expenses-43.** Only an Admin can read a full IBAN in an audit entry.
- **Expenses-12.** After an account merge, the account that remains owns the expense reports of both accounts.
- **Expenses-46.** An account merge does not change the legal name and IBAN already copied onto submitted reports.

### Who sees and decides

- **Expenses-13.** Whoever may see an expense report sees all of it, payment status included; only the full IBAN is held back.
- **Expenses-14.** The submitter can edit a report only while it is a Draft.
- **Expenses-47.** A finance admin can edit a report while it is a Draft, Submitted or CoordinatorEndorsed.
- **Expenses-48.** An edit by a finance admin does not remove an endorsement that the report already has.
- **Expenses-15.** A first reviewer or finance admin may decide on their own report.
- **Expenses-49.** The audit log names who signed each decision on a report.
- **Expenses-50.** A report endorsed by its own submitter is marked as self-endorsed.
- **Expenses-16.** Every decision is taken on the report's own page, with its lines and receipts in view, never from the queue.

### Lifecycle

- **Expenses-17.** A report is a Draft until it is submitted.
- **Expenses-51.** The first reviewer can endorse a submitted report before it is approved.
- **Expenses-52.** A rejected report goes back to Draft.
- **Expenses-53.** The submitter can withdraw a submitted report until it is approved.
- **Expenses-18.** An Approved or Withdrawn report is final, so nobody can edit, reject or withdraw it.
- **Expenses-19.** Submitting needs a subject, at least one line, the member's legal first and last name, and an IBAN on file.
- **Expenses-20.** Every receipt, proof row and invoice line needs its file before the report can be submitted; no-receipt lines and old travel lines do not.
- **Expenses-21.** A finance admin can approve a Submitted report before a coordinator endorses it.
- **Expenses-22.** A report with neither a budget category nor a pre-approval has no first reviewer and goes straight to a finance admin.

### Lines

- **Expenses-23.** A first reviewer can decline a line while the report is Submitted.
- **Expenses-54.** A finance admin can decline a line of a submitted report until the report is approved.
- **Expenses-55.** Declining a line always needs a reason.
- **Expenses-56.** A proof row cannot be declined by itself.
- **Expenses-24.** A declined line and its reason stay visible to the submitter, also after the report is rejected and submitted again.
- **Expenses-57.** A decline is cleared only when a reviewer undoes it, the line is removed or the line's file is replaced.
- **Expenses-25.** A proof row is a receipt that backs one invoice line on the same report, never another proof row.
- **Expenses-58.** Removing an invoice line also removes its proof rows.
- **Expenses-26.** A no-receipt line always says why there is no receipt.
- **Expenses-27.** An old travel line can be removed but not edited, because it was accepted without a receipt for an amount that Humans worked out.

### Booking

- **Expenses-28.** A member chooses an active Holded expense account; the budget category and year follow from that account and are never chosen separately.
- **Expenses-29.** Once submitted, a report that belongs to a budget year can never move to a different one, neither by an edit nor by an account change at approval.
- **Expenses-30.** Each accepted line that falls within the cap, fully or partly, is booked in Holded as one purchase document with its own file.
- **Expenses-59.** Declined lines, proof rows and lines completely above the cap are not booked in Holded.
- **Expenses-31.** The lines of a report are booked in order until the cap is used up.
- **Expenses-60.** The line that goes over the cap is booked at its receipt amount, with a negative line for the part above the cap.
- **Expenses-32.** Duplicate expense bookings in Holded are corrected when found.

### Pre-approvals

- **Expenses-33.** Submitting caps a pre-approved report at the pre-approval's current amount, or at a lower cap a reviewer set before.
- **Expenses-40.** A reviewer cannot raise the cap of a pre-approved report above the pre-approval.
- **Expenses-41.** On a pre-approved report, a blank cap means the pre-approval's amount.
- **Expenses-34.** A report can claim only an open pre-approval of the member it was filed for, up to the claim deadline (Preapprovals-9).
- **Expenses-35.** A pre-approved report is booked to the program's account, outside the budget.
- **Expenses-61.** After a pre-approved report is submitted, its account and its pre-approval can change only once the report is rejected.
- **Expenses-36.** Submitting a report claims its pre-approval.
- **Expenses-62.** Approving a report uses up its pre-approval.
- **Expenses-63.** Withdrawing a report, or removing the pre-approval from a draft, frees the pre-approval.
- **Expenses-64.** A rejected report keeps its claim on the pre-approval.
- **Expenses-37.** A report on a revoked pre-approval can be neither submitted nor approved.
- **Expenses-65.** A report on a revoked pre-approval says that the pre-approval is revoked.
- **Expenses-66.** A report on a revoked pre-approval can still be withdrawn.
- **Expenses-67.** A revoked pre-approval can be removed from a report once the report is a draft.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any member | File a report, see their own, edit it while Draft, submit it, withdraw it before approval, set their own IBAN |
| First reviewer | See the reports they review. While Submitted: endorse, reject, set or lower the cap, decline a line or undo a decline |
| Finance Admin, Admin | See every report, and do all a first reviewer can on any of them. Until approval: approve or reject, decline a line, change the account when approving, add a no-receipt line. Always: retry a failed booking, and link a member to their Holded creditor account |
| Finance Admin, Admin, for another member | File, edit and submit the report, and set the member's IBAN |
| Board | The count and requested total of all reports, without the reports |
| Admin | Reveal a member's full IBAN, on Finance's page |

A budget coordinator reviews through the `Expenses.Manage` permission on the category's team or a team above it. The rules per action are in [`authorization.md`](authorization.md).

## Negative Access Rules

- A member **cannot** see another member's report or its files, not even by the file's direct address.
- A first reviewer **cannot** approve a report.
- A first reviewer **cannot** edit, file or submit a report for somebody else.
- A budget coordinator **cannot** review a pre-approved report.
- A program manager **cannot** review a report from another program.
- A submitter **cannot** set the cap of a report.
- A submitter **cannot** decline a line.
- A finance admin **cannot** withdraw a member's report.
- A member's data export **cannot** contain what they did on somebody else's report.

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

- **Every step** of a report writes an audit entry: submit, endorse, reject, approve, withdraw, account change, line decline and its undo, file upload and removal, and the outcome of each booking.
- **Filing or editing a report for another member** writes an audit entry that names both people.
- **Creating or changing one's own draft** writes no audit entry, except for its files and IBAN.
- **Approving a report** queues its booking in Holded.
- **Approving a report** emails the submitter the payable amount and the masked IBAN.
- **A failed email** never undoes the approval of a report.
- **Every five minutes** the queued bookings are sent to Holded.
- **Sending a member's booking to Holded** is followed by reading the member's creditor account back.
- **A data export** contains the member's reports and the audit entries about them.
- **Erasing a member** keeps their reports, names and IBANs included: Spanish law requires accounting records for six years (Código de Comercio art. 30).

## Architecture

**Owning services:** `ExpenseReportService` (reports, lines, files, reads), `ExpenseReviewService` (decisions), `ExpenseReportBackgroundProcessor` (Holded push), `ExpenseHoldedBookingService` (bookings, for Finance)
**Owned tables:** `expense_reports`, `expense_lines`, `expense_attachments`, `expense_holded_outbox_events`
**Caching:** none; reports are personal, change often and are read rarely.

| Public interface | For |
|---|---|
| `IExpenseReportService` | Reading reports, files and the review queue as the signed-in caller |
| `IExpenseHoldedBookingService` | Finance's duplicate check and reconciliation. Separate, because Expenses already depends on Finance |

What the code does on purpose, and a change could easily break:

- **Holded has no test company.** Demo data must never reach it, so the demo story makes nothing where a Holded key is set and never approves a report.
- **Without a Holded key nothing is sent.** Every call would fail for good and write off the whole queue.
- **A push that has started ignores cancellation.** Losing a document's id would book it twice on retry.
- **Finance matches documents by their exact text**: `ER: ` plus the line's description. Changing it breaks the duplicate check.
- **A temporary failure is retried with growing waits, ten times at most.** After that, or on a permanent error, a finance admin has to retry it.
- **One report changes state at a time**, so two reports cannot claim the same pre-approval.
- **A file is deleted only once the database shows nothing uses it**, also after a failed save.
- **The edit window is checked in the service, not the repository**, because it differs for the submitter and a finance admin.
- **The member's Holded statement is shown as Holded has it.** Mixing in our own reports makes it impossible to reconcile.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
