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

**Deliberate choices.** Holded is the accounting record; Humans copies it and adds to it, but keeps no books of its own. When Humans is not sure, it shows the problem and leaves the decision to a person. A missing figure is shown as unknown, never as zero. Board can read everything here and change nothing.

**Out of scope.** Planning (Budget), approving claims (Expenses), the connection to Holded and its copies (Holded), and filing taxes, which the accountant does.

How a reimbursement goes from claim to bank and back to zero is in [the reimbursement process](expense-reimbursement-process.md).

## Invariants

"Finance admin" means a human with the Finance Admin or Admin role.

### Access and privacy

- **Finance-1.** Only Finance Admin, Board and Admin can open a Finance page, and only Finance Admin and Admin can change anything there.
- **Finance-2.** Only an Admin can reveal a member's saved IBAN from their admin page, and every reveal is audited against that member.
- **Finance-3.** The creditor statement shows the full IBAN on purpose, because the treasurer needs it; besides that, the Admin reveal and the file sent to the bank, Finance masks IBANs everywhere.

### Budget actuals

- **Finance-4.** A purchase document goes to one budget category, by its booked Holded account first and its tags second; with neither, it waits on the Unmatched list.
- **Finance-5.** A document booked to a managed account counts as matched, but belongs to no category and no budget year's actuals.
- **Finance-6.** A document counts in full toward one category, chosen by its first line's account and all its tags; it is never split.
- **Finance-7.** Only documents approved in Holded count toward actuals, at their total including VAT, and the documents listed behind a figure are exactly the ones it sums.
- **Finance-8.** A document counts in the budget year of its category, whatever its date.

### Expense accounts

- **Finance-9.** Finance never deletes a Holded expense account, or a budget category's link to one.
- **Finance-10.** Asking for a new expense account under a name an open Holded account already has links that account instead of creating a second one.

### Creditor accounts

- **Finance-11.** A creditor account belongs to at most one member, counting merged accounts as one; if two are linked to it, neither can be paid until an Admin unlinks the wrong one.
- **Finance-12.** Only accounts 40000000 to 41999999 can be linked to a member or paid.
- **Finance-13.** A member has a linked Holded account if they have an expense report or another reason to have one.
- **Finance-14.** A member is linked to one creditor account number, once, and Humans never changes it. Their contact is the one contact Holded has on that account; with none, or two, nothing is pushed or paid until it is fixed in Holded. The link is made by their first expense push, to the unlinked contact in Holded with their name and IBAN, or else a new one; Holded numbers a new contact with that first expense. A finance admin can link a member who has none.
- **Finance-15.** Only an Admin can unlink a member, and not once a payout file has paid them on that account.
- **Finance-16.** A merge gives the archived account's creditor link to the surviving account only if that has none; if both have one, both stay, to be settled in Holded.

### SEPA payouts

- **Finance-17.** A payout pays what the association owes a member, in full or in part, and never marks an expense report as paid.
- **Finance-18.** A creditor account can be paid only when it is linked to exactly one member, money is owed on it, its linked contact has an IBAN, Holded shows no duplicate documents for that member, and no payout file from the last 90 days holds an unbooked transfer to it.
- **Finance-19.** One bad transfer refuses the whole file: an account that cannot be paid or is selected twice, an invalid IBAN, or an amount below €0.01, with more than two decimals, above what is owed, or above the per-transfer cap entered for that batch.
- **Finance-20.** A payout goes to the IBAN on the member's linked Holded contact, read from Holded when the file is made. The member's current name and IBAN in Humans are first carried to that contact. If the read or the update fails, Holded still shows another IBAN than the member's, or duplicates cannot be ruled out, no file is made.
- **Finance-21.** Every file is kept exactly as sent, with who made it, when, and each transfer in it.
- **Finance-22.** The association's name, IBAN, bank presenter id and the accounts bookings are paid from are configured, never guessed; without them, payout or booking is unavailable.

### SEPA booking

- **Finance-23.** A transfer is booked only against the outgoing bank line that paid it, and only once.
- **Finance-24.** Booking runs unattended only when the bank line's text names the creditor account; a line matched on amount and date alone, or one that pays a whole file, needs a finance admin's approval.
- **Finance-25.** When Humans cannot tell which transfer a bank line paid, it books nothing; the one exception is equal amounts in one file with exactly as many matching lines, which are interchangeable.
- **Finance-26.** A transfer can be booked only while its member is linked to the account the file paid.
- **Finance-27.** Booking records the full amount that left the bank, even if less is owed now: it pays the member's approved open documents, oldest first and never beyond what each still owes, and puts the rest in one journal entry.
- **Finance-28.** A failed booking stays unbooked, and a retry posts only what is missing; if Humans cannot tell what was already posted, it posts nothing and leaves it to a human.
- **Finance-29.** A transfer can be withdrawn only while it has no booking, bank line or posted payment; it stays on record, is never booked, and no longer stops its account being paid.
- **Finance-30.** Cancelling a file withdraws all its remaining transfers or none.

### Duplicates and reconciliation

- **Finance-31.** A Holded document is deleted as a duplicate only when its description, amount and notes, as Holded has them at that moment, match an expense line that already has its own document.
- **Finance-32.** The expense reconciliation only reports: it never changes anything or blocks a payout, and it says it is unavailable when it cannot read what it needs.

### Pleo

- **Finance-33.** Nothing from Pleo is booked, corrected or attached in Holded until a finance admin starts it.
- **Finance-34.** Only settled card spend and refunds with a euro amount and a category on an open 629 account are booked; wallet top-ups and out-of-pocket claims are not, and a missing receipt does not block booking.
- **Finance-35.** A Pleo entry gets at most one purchase in Holded, and one Holded may already have taken is flagged for checking, never created again.
- **Finance-36.** A booked Pleo purchase is never edited: a refund is its own purchase on its own category's account, and a later change in Pleo is corrected by a new journal entry.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Finance Admin, Admin | Everything on the Finance pages: accounts, creditor links, payouts, booking, reconciliation |
| Board | Read the same pages |
| Admin | Additionally: see a member's masked bank details on their admin page, and reveal the full IBAN |

## Negative Access Rules

- Members and coordinators **cannot** open any Finance page.
- Board **cannot** change, pay or book anything.
- Finance Admin and Board **cannot** use the IBAN reveal on a member's admin page.
- The assistant tools for Finance **cannot** change anything, or return a member's email, phone, address or tax code.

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

- **Making a payout file**, or **withdrawing one transfer**, emails the members concerned. Booking a transfer or cancelling a whole file emails nobody. A failed email never undoes the work.
- **Linking, paying, booking, withdrawing, deleting a duplicate, creating an account and revealing an IBAN** each write an audit entry.
- **A member's first expense booking** finds or creates their Holded contact and links its account.
- **Every two hours** new bank lines are read and the transfers they name are booked.
- **Every night, and before a payout,** changed names and IBANs are carried to members' Holded contacts. Every night the expense reconciliation is checked, and the day's difference is stored.
- **A data export** holds the member's masked IBAN, creditor link, payouts, ledger lines and Holded contact. An account shared with another member is left out until an Admin settles it.
- **Erasing a member** deletes their bank details and creditor link. Payouts and ledger lines stay, because the law requires accounting records to be kept.

## Architecture

**Owning services:** `Service` (accounts, creditors, payouts, booking, duplicates), `PaymentDetailsService` (members' IBANs), `FinanceOverviewService` and `FinanceTodoService` (overview, to-do and reconciliation pages), `CashFlowService` (forecast), `PleoBooking` (Pleo)
**Owned tables:** `finance_holded_category_maps`, `finance_holded_managed_accounts`, `finance_holded_creditor_contacts`, `finance_sepa_payout_files`, `finance_sepa_payout_transfers`, `finance_stripe_ledger_links`, `finance_settings`, `finance_pleo_booking_claims`, `finance_pleo_receipt_uploads`, `finance_manual_todo_items`, `finance_daily_account_differences`, `finance_payment_details`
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
- **A Pleo claim is saved before the purchase is created.** If Holded does not answer, the entry is checked by hand instead of booked again.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [payouts](features/sepa-payout.md), [overview and reconciliation](features/reconciliation.md), [statements](features/financial-statements.md), [tax comparison](features/tax-forms.md)
