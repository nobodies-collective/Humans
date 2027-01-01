<!-- freshness:triggers
  src/Sections/Humans.Finance/**
  src/Sections/Humans.Finance.Contracts/**
  src/Sections/Humans.Holded/Services/HoldedClient.cs
  src/Sections/Humans.Holded/Services/HoldedClient.cs
  src/Sections/Humans.Holded/Services/Service.cs
  src/Sections/Humans.Budget/Controllers/BudgetAdminController.cs
  src/Sections/Humans.Expenses/Services/ExpenseReportService.cs
  src/Sections/Humans.Expenses/Services/ExpenseHoldedBookingService.cs
  src/Sections/Humans.Backdoor/Controllers/BackdoorFinanceController.cs
-->
<!-- freshness:flag-on-change
  FinanceController routes or auth policies (FinancePolicies.Read / Manage) — review when FinanceController or the section's cross-section contracts (IBudgetService, IHoldedService, IUserService) change. Holded attribution logic (Account → Tag → Managed → Unmatched) and the provisioning model reviewed when HoldedMatcher, IFinanceService, HoldedCategoryMap, or the managed-account registry (HoldedManagedAccount) change.
-->

# Finance

## Purpose

Finance is where the treasurer sees what really happened to the money, and acts on it. Budget plans the year; Finance shows actual spending against that plan, pays members what the association owes them, and keeps Holded, the bank, Stripe and Pleo in agreement.

**What good looks like.** The treasurer opens one page and knows how much cash there is, what is owed and what needs doing. Members are paid the right amount, once, to the right account. Every difference between our books and the outside world is visible and leads to the page that settles it.

**Deliberate choices.** Holded is the accounting record; Humans copies it and adds to it, but keeps no books of its own. When Humans is not sure, it shows the problem and leaves the decision to a person. A missing figure is shown as unknown, never as zero. Board can read every page here and change nothing.

**Out of scope.** Planning (Budget), approving claims (Expenses), the connection to Holded and its copies (Holded), and filing taxes, which the accountant does.

How a reimbursement goes from claim to bank and back to zero is in [the reimbursement process](expense-reimbursement-process.md).

## Invariants

- **Finance-71.** Holded is the accounting record; Humans keeps no books of its own.
- **Finance-2.** An IBAN is masked except where a payment needs it, and every reveal is audited.
- **Finance-4.** A purchase counts in full toward at most one budget category, chosen by its Holded account or else its tags.
- **Finance-70.** An amount with a fraction of a cent is refused, never rounded.
- **Finance-11.** A creditor account belongs to at most one member.
- **Finance-17.** A payout never pays a member more than the association owes them.
- **Finance-39.** A member is not paid while Holded shows duplicate documents for them or an earlier transfer is still open.
- **Finance-20.** A payout goes to the member's current IBAN, and only when Holded has that same IBAN. Clearing the IBAN in Humans blocks new payouts.
- **Finance-21.** Every file is kept exactly as sent, with who made it, when, and each transfer in it.
- **Finance-23.** A transfer is booked once, against the bank line that paid it.
- **Finance-24.** Humans matches a bank line to a payout; only a finance admin books it.
- **Finance-31.** A Holded document is deleted as a duplicate only when it matches an expense line that already has its own document.
- **Finance-33.** Nothing from Pleo is booked in Holded until a finance admin starts it, and each entry is booked once. Multiple Holded purchases for one entry require manual review before booking.
- **Finance-34.** Only settled money from Pleo is booked, never top-ups or out-of-pocket claims.
- **Finance-7.** Only documents approved in Holded count as spent.
- **Finance-14.** A member is linked to one creditor account, and Humans never changes that link by itself.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Finance Admin, Admin | Everything on the Finance pages: accounts, creditor links, payouts, booking, reconciliation |
| Board | Read the same pages |
| Admin | Additionally: see a member's masked bank details on their admin page, and reveal the full IBAN |

## Concepts

- **Purchase document**: a bill or claim in Holded.
- **Actuals**: what was really spent per budget category, taken from purchase documents because budgets include VAT and the ledger does not.
- **Managed account**: an expense account made for something outside the budget, such as a workgroup.
- **Creditor account**: the account in Holded (40000000 to 41999999) that shows what we owe one member or supplier.
- **Creditor link**: which creditor account a member is.
- **Payout file**: a SEPA file the treasurer uploads to the bank, with one **transfer** per member. Making it settles nothing.
- **Booking**: recording in Holded that a bank line paid a transfer. Only then does the balance change.
- **Payment details**: the IBAN a member gave us to be paid on.

## Triggers

None.

## Architecture

**Owning services:** `Service` (accounts, creditors, payouts, booking, duplicates), `PaymentDetailsService` (members' IBANs), `FinanceOverviewService` and `FinanceTodoService` (overview, to-do and reconciliation pages), `CashFlowService` (forecast), `PleoBooking` (Pleo)
**Owned tables:** `finance_holded_category_maps`, `finance_holded_managed_accounts`, `finance_holded_creditor_contacts`, `finance_sepa_payout_files`, `finance_sepa_payout_transfers`, `finance_stripe_ledger_links`, `finance_settings`, `finance_pleo_booking_claims`, `finance_pleo_receipt_uploads`, `finance_manual_todo_items`, `finance_payment_details`
**Caching:** none here; pages read Holded's, Stripe's and Pleo's local copies.

| Public interface | For |
|---|---|
| `IFinanceService` | Actuals (Budget); accounts, IBAN and creditor balance (Expenses); accounts (Preapprovals); reports (Backdoor) |
| `IFinanceWrite` | Setting an IBAN and creating a creditor contact (Expenses); creating and retiring expense accounts (Workgroups) |

What the code does on purpose, and a change could easily break:

- **Never update a Holded contact directly.** Holded replaces the whole contact and creates a second creditor account. Only the name and IBAN update does it, by reading the whole contact and writing it back.
- **Never edit a Holded purchase.** Holded posts it a second time.
- **Finance writes to Holded's books only to book a payout or a Pleo entry**, never to move debts between accounts.
- **The account number is the link, not the contact id.** It is what people see in Holded, in the ledger and on the bank line. The saved `HoldedContactId` only names a new member's contact until Holded gives it a number.
- **Holded gives every supplier a creditor account**, so reads keep to the creditor range or ordinary vendors could be linked to a member.
- **Holded does not say which receipts a purchase has**, so our own upload record is the only one.
- **Holded trims spaces in descriptions**, so matching normalizes both sides.
- **The bank gives no text on most lines**, which is why amount and date matches need a person.
- **The bank's balance is set against the ledger only when the two mirrors can cover the same days.** Otherwise a line reconciled since the ledger was read would show as a break.
- **A Pleo claim is saved before the purchase is created.** If Holded does not answer, the entry is checked by hand instead of booked again.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [the finance lead's pages, as planned](features/finance-rework.md), [payouts](features/sepa-payout.md), [overview and reconciliation](features/reconciliation.md), [spending](features/spending.md), [statements](features/financial-statements.md), [tax comparison](features/tax-forms.md)
