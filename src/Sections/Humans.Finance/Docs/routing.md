<!-- freshness:triggers
  src/Sections/Humans.Finance/Controllers/**
-->
<!-- freshness:flag-on-change
  The pages and actions of Finance: review when a route is added, renamed or removed.
-->

# Finance routes

Who may use them: [authorization](authorization.md). Every route is under `/Finance`; Budget's admin pages are at `/Budget/Admin`.

| Page | Shows |
|------|-------|
| `/` | Overview: the cash table, position, budget against actuals, runway, income |
| `/ToDo` | What needs doing now, in order |
| `/Breaks` | Every check of two records, the ones that are off first |
| `/Pay` | Paying members in three steps, unpaid supplier bills, card spend |
| `/Spending?year=` | [Spending](features/spending.md): expenses by account path, against budget |
| `/Statements` | [Financial statements](features/financial-statements.md) |
| `/CashFlow?period=` | Cash forecast, `weekly` or `monthly` |
| `/TaxForms?year=&quarter=` | [Tax comparison](features/tax-forms.md) |
| `/Creditors`, `/Creditors/{accountNum}` | What we owe members, and one account's statement |
| `/Sepa` | [Payout files](features/sepa-payout.md) and their booking |
| `/Pleo` | Pleo against Holded |
| `/ExpenseRecon?year=`, `/SupplierRecon?year=`, `/StripeRecon?year=` | Expense reports, supplier documents and Stripe against Holded |
| `/HoldedAccounts` | Budget categories and their Holded accounts |
| `/HoldedUnmatched`, `/HoldedDuplicates` | Documents without a category, and documents booked twice |

| Action (POST) | Does |
|---------------|------|
| `/HoldedAccounts/Provision` | Creates the missing Holded accounts |
| `/HoldedSync/Run` | Fetches purchase documents now |
| `/HoldedDuplicates/Apply` | Deletes the confirmed duplicates |
| `/Creditors/Link`, `/Creditors/Unlink` | Links a member to their account in Holded; undoes a mistaken link (Admin only) |
| `/Creditors/ConfirmChange` | Copies a member's changed name or IBAN to Holded, so they can be paid again |
| `/Sepa/Review`, `/Sepa/Generate` | Checks a batch without saving it; makes the bank file |
| `/Sepa/Book`, `/Sepa/BookMatches`, `/Sepa/BookFile` | Books one transfer; a file with one bank line per transfer; a file the bank debited as one line |
| `/Sepa/Withdraw`, `/Sepa/CancelFile` | Withdraws one transfer; cancels a whole file |
| `/Pleo/Book`, `/Pleo/Receipts`, `/Pleo/Corrections` | Books Pleo entries, attaches receipts, posts corrections |
| `/ToDo/Items`, `/ToDo/Items/{id}/Done` | Adds or ticks off a manual to-do |
| `/StripeLinks`, `/PleoSettings` | Save the Finance tab of `/Settings` |
| `/Admin/Members/{id}/RevealIban` | Shows a member's full IBAN once |
