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

**Deliberate choices.** Holded is the accounting record; Humans copies it and adds to it, but keeps no books of its own. When Humans is not sure, it shows the problem and leaves the decision to a person. A missing figure is shown as unknown, never as zero. Board can read every page here, with IBANs masked, and change nothing.

**Out of scope.** Planning (Budget), approving claims (Expenses), the connection to Holded and its copies (Holded), and filing taxes, which the accountant does.

How a reimbursement goes from claim to bank and back to zero is in [the reimbursement process](expense-reimbursement-process.md).

## Invariants

"Finance admin" means a human with the Finance Admin or Admin role.

### Access and privacy

- **Finance-1.** Only Finance Admin, Board and Admin can open a Finance page.
- **Finance-43.** Only Finance Admin and Admin can change anything on a Finance page.
- **Finance-2.** Only an Admin can reveal a member's saved IBAN on that member's admin page.
- **Finance-44.** Every reveal of a member's saved IBAN is written to the audit log under that member.
- **Finance-3.** The creditor statement shows the full IBAN to Finance Admin and Admin, because they make the payments.
- **Finance-41.** Besides the creditor statement, only an Admin's look at one member's IBAN (Finance-2) and the file for the bank show a full IBAN.
- **Finance-42.** The Board sees every IBAN masked.

### Budget actuals

- **Finance-4.** A purchase gets its budget category from its Holded account or, if that does not decide it, from its tags.
- **Finance-45.** A purchase is shown as Unmatched when neither its Holded account nor its tags decide where it belongs.
- **Finance-5.** A purchase booked to a managed account counts as matched.
- **Finance-46.** A purchase booked to a managed account is left out of all budget categories and yearly actuals.
- **Finance-6.** A purchase document counts in full toward one budget category and is never split.
- **Finance-47.** The budget category of a purchase document is chosen by the account of its first line and by all its tags.
- **Finance-7.** Budget actuals count each approved purchase at its full total, VAT included.
- **Finance-48.** The breakdown of the budget actuals shows the same purchases as the total.
- **Finance-8.** A document counts in the calendar year of its date in the association's time zone.

### Expense accounts

- **Finance-9.** Finance never deletes a Holded expense account, or a budget category's link to one.
- **Finance-10.** When an open Holded expense account already has the requested name, Finance links to that account instead of creating a new one.

### Creditor accounts

- **Finance-11.** Each creditor account and its Holded contact belong to at most one member, and a member's merged Humans accounts count as one member.
- **Finance-49.** If Holded gives several members the same creditor account, nothing is paid from that account until a finance admin settles the clash.
- **Finance-12.** Only accounts 40000000 to 41999999 can be linked to a member or paid.
- **Finance-13.** A member has a linked Holded account if they have an expense report or another reason to have one.
- **Finance-14.** Only a finance admin can change which Holded account a member is linked to.
- **Finance-50.** When Holded reports a different account for a member than the linked one, the difference is marked for Finance to review.
- **Finance-15.** Unbinding a member removes the member's whole creditor link.
- **Finance-51.** After a member is unbound, sending their expense to Holded never links them to a contact that belongs to another member.
- **Finance-16.** A merge gives the archived account's creditor link to the surviving account only if that has none; if both have one, both stay for a finance admin to settle.

### SEPA payouts

- **Finance-17.** A payout pays what the association owes a member, in full or in part.
- **Finance-52.** A payout never marks an expense report as paid.
- **Finance-18.** A creditor account can be paid only when it is linked to exactly one member.
- **Finance-37.** A creditor account can be paid only while money is owed on it.
- **Finance-38.** A creditor account can be paid only when its Holded contact has an IBAN.
- **Finance-39.** A member is not paid while Holded shows duplicate documents for them.
- **Finance-40.** A creditor account is not paid while an earlier transfer to it is still waiting to be booked or withdrawn, however old.
- **Finance-19.** A payout file is refused as a whole if one transfer in it is invalid.
- **Finance-53.** A transfer in a payout file is valid only if its creditor account is payable (Finance-18) and appears once in the file, and its IBAN is valid.
- **Finance-54.** A transfer amount in a payout file is in whole cents, at least €0.01, and not above the amount owed or the batch cap.
- **Finance-20.** A payout goes to the IBAN that the member's linked Holded contact has at the moment the file is made.
- **Finance-55.** No payout file is made if an IBAN cannot be read from Holded or duplicate documents cannot be ruled out.
- **Finance-21.** Every file is kept exactly as sent, with who made it, when, and each transfer in it.
- **Finance-22.** The association's name, IBAN, bank presenter id and the accounts that bookings are paid from are set in the configuration, never guessed.
- **Finance-56.** A payout or booking is unavailable while the association's details for it (Finance-22) are not configured.

### SEPA booking

- **Finance-23.** A transfer is booked only against the outgoing bank line that paid it.
- **Finance-57.** A transfer is booked only once.
- **Finance-24.** A bank line is booked without a finance admin's approval only if its text names the creditor account, not if only its amount and date match or if it pays a whole file.
- **Finance-25.** A bank line that could pay more than one transfer stays unbooked, but equal transfers in one payout file may be paired with bank lines when exactly as many bank lines match them.
- **Finance-26.** A transfer can be booked only while its member is linked to the creditor account and the Holded contact that the transfer paid, or to the account alone if no contact was recorded.
- **Finance-27.** Booking a transfer always covers the whole amount that left the bank.
- **Finance-58.** A booked transfer pays the member's approved open documents, oldest first, each up to what is still owed on it.
- **Finance-59.** The part of a booked transfer that pays no open document goes into one journal entry.
- **Finance-28.** A transfer whose booking fails stays unbooked.
- **Finance-60.** A retry of a failed booking posts only what is still missing.
- **Finance-61.** If Humans cannot tell what a failed booking already posted, it posts nothing and leaves the booking to a person.
- **Finance-29.** A transfer can be withdrawn only while it has no booking, bank line or posted payment.
- **Finance-62.** A withdrawn transfer stays on record but is never booked.
- **Finance-63.** A withdrawn transfer no longer stops its creditor account from being paid.
- **Finance-30.** Cancelling a file withdraws all its remaining transfers or none.

### Duplicates and reconciliation

- **Finance-31.** A Holded document is deleted as a duplicate only when its description, amount and notes, as Holded has them at that moment, match an expense line that already has its own document.
- **Finance-32.** The expense reconciliation only reports, and never changes anything or blocks a payout.
- **Finance-64.** The expense reconciliation says that it is unavailable when it cannot read what it needs.

### Pleo

- **Finance-33.** Nothing from Pleo is booked, corrected or attached in Holded until a finance admin starts it.
- **Finance-34.** Only settled Pleo card spend and refunds are booked, never wallet top-ups or out-of-pocket claims.
- **Finance-65.** A Pleo entry is booked only if it has a euro amount and a category on an open 629 account.
- **Finance-66.** A missing receipt does not stop a Pleo entry from being booked.
- **Finance-35.** Each Pleo entry gets at most one purchase in Holded.
- **Finance-67.** If an earlier booking of a Pleo entry may have gone through, the entry is marked for review and otherwise left alone.
- **Finance-36.** A booked Pleo purchase is never edited.
- **Finance-68.** A Pleo refund is booked as its own purchase, on the account of its own category.
- **Finance-69.** A change in Pleo after the purchase was booked is corrected with a new journal entry.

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
- The Finance tools that AI programs use through `/mcp` **cannot** change anything.
- The Finance tools that AI programs use through `/mcp` **cannot** return a member's email, phone, address or tax code.

## Concepts

- **Purchase document**: a bill or claim in Holded.
- **Actuals**: what was really spent per budget category, taken from purchase documents because budgets include VAT and the ledger does not.
- **Managed account**: an expense account made for something outside the budget, such as a workgroup.
- **Creditor account**: the account in Holded (40000000 to 41999999) that shows what we owe one member or supplier.
- **Creditor link**: which member a Holded contact, and so its creditor account, belongs to.
- **Payout file**: a SEPA file the treasurer uploads to the bank, with one **transfer** per member. Making it settles nothing.
- **Booking**: recording in Holded that a bank line paid a transfer. Only then does the balance change.
- **Payment details**: the IBAN a member gave us to be paid on.

## Triggers

- **Making a payout file** or **withdrawing one transfer** emails the members concerned.
- **Booking a transfer** or **cancelling a whole payout file** emails nobody.
- **A failed email** never undoes the payout file or the withdrawal that it was about.
- **Linking, paying, booking, withdrawing, deleting a duplicate, creating an account and revealing an IBAN** each write an audit entry.
- **A member's first expense booking** creates and links their Holded contact.
- **Every two hours** new bank lines are read and the transfers they name are booked.
- **Every night** members' changed names and IBANs are copied to their Holded contacts.
- **Every night** the expense reconciliation is checked.
- **Every night** the total difference between the cash accounts in Holded and their real balances is stored for that day.
- **A data export** holds the member's masked IBAN, creditor link, payouts, ledger lines and Holded contact.
- **A Holded account that two members share** is left out of their exports until a finance admin settles it.
- **A data export** says so when a shared Holded account was left out of it.
- **Erasing a member** deletes their bank details and creditor link.
- **Erasing a member** keeps their payouts and ledger lines, because the law requires accounting records to be kept.

## Architecture

**Owning services:** `Service` (accounts, creditors, payouts, booking, duplicates), `PaymentDetailsService` (members' IBANs), `FinanceOverviewService` and `FinanceTodoService` (overview, to-do and reconciliation pages), `CashFlowService` (forecast), `PleoBooking` (Pleo)
**Owned tables:** `finance_holded_category_maps`, `finance_holded_managed_accounts`, `finance_holded_creditor_contacts`, `finance_sepa_payout_files`, `finance_sepa_payout_transfers`, `finance_stripe_ledger_links`, `finance_settings`, `finance_pleo_booking_claims`, `finance_pleo_receipt_uploads`, `finance_manual_todo_items`, `finance_daily_account_differences`, `finance_payment_details`
**Caching:** none here; pages read Holded's, Stripe's and Pleo's local copies.

| Public interface | For |
|---|---|
| `IFinanceService` | Actuals (Budget); accounts, IBAN and creditor balance (Expenses); accounts (Preapprovals); reports (Backdoor) |
| `IFinanceWrite` | Setting an IBAN and creating a creditor contact (Expenses); creating and retiring expense accounts (Workgroups) |

What the code does on purpose, and a change could easily break:

- **Never update a Holded contact directly.** Holded replaces the whole contact and creates a second creditor account. Only the nightly link check does it, by reading and merging first.
- **Never edit a Holded purchase.** Holded posts it a second time.
- **Finance writes to Holded's books only to book a payout or a Pleo entry**, never to move debts between accounts.
- **Creditor accounts are found through the Holded contact, never the stored number**, so two members on one contact show up as a clash.
- **The database allows two members on one creditor account.** A unique index would make an expense push fail halfway when Holded itself assigns the clash; the service checks instead.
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
