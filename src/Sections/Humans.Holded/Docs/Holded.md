<!-- freshness:triggers
  src/Sections/Humans.Holded/**
  src/Sections/Humans.Expenses/Jobs/HoldedExpenseOutboxJob.cs
-->
<!-- freshness:flag-on-change
  What the copies promise (never short, replaced whole), who may trigger a sync, and the contact and payment rules: review when a sync, the write interface or the pages change.
-->

# Holded

## Purpose

Holded (the company) is a SaaS vendor that holds the association's accounting books and records. This section is our interface and conduit to that vendor. It keeps its jobs apart: it keeps cached copies of the book, purchase documents, contacts and bank feed so no page ever waits on Holded, and it is the one connector other sections use to book, pay and invoice. Holded's API has quotas, so keeping that cache current and metering every call against the allowance is part of the job.

Good looks like: every balance a member or admin sees comes from the cache, the cache is never silently short, and every call is counted. The section's own pages show the cached copies and the API-call accounting, nothing more. Out of scope: summaries and decisions about money (Finance owns them; Expenses and Store decide in their own lanes), and keying anything by member.

## Invariants

- **Holded-6.** Only this section talks to Holded, and every call is counted.
- **Holded-3.** An account whose copied lines do not add up to Holded's own total is shown as a mismatch.
- **Holded-9.** A payment or journal entry that Holded accepted is never reported as failed, so nobody sends it twice.
- **Holded-10.** Nothing already booked in Holded is edited: a mistake gets a new entry, or a corrective invoice.
- **Holded-13.** Pages show our own copy of Holded's data and never wait for Holded, except for the list of treasury accounts, and then five seconds at most.
- **Holded-1.** A copy that could not be read completely never replaces the last good one.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board | Read every `/Holded` page and the read-only assistant tools |
| FinanceAdmin, Admin | All Board capabilities. Additionally: Sync now, full resync, and refresh the usage figure |

## Concepts

- **Mirror**: our copy of part of Holded. Holded stays the source; a mirror can always be rebuilt.
- **Ledger line**: one leg of a journal entry in Holded's daybook.
- **Chart**: the list of accounts with Holded's own totals.
- **Purchase document**: a bill or claim owed by us. **Sales document**: an invoice or simplified invoice we issue.
- **Treasury account**: a bank or payment-gateway account in Holded, each with its own **bank feed**.
- **Mismatch**: an account whose lines do not add up to Holded's total.
- **Monthly call budget**: how many API calls our plan allows, about 2,000.

## Triggers

None.

## Architecture

**Owning services:** `Service` (the mirrors, their syncs and the pages), `HoldedWrite` (changes other sections ask for), `HoldedNightlySync` (the nightly run)
**Owned tables:** `holded_ledger_lines`, `holded_accounts`, `holded_purchase_docs`, `holded_bank_movements`, `holded_contacts`, `holded_sync_states`, `holded_api_calls`
**Caching:** `CachingHoldedService` holds the mirror in memory: ledger lines per account, and one snapshot of balances, chart, purchase documents and contacts. Every sync clears it. Bank movements and the admin pages read the tables. The list of treasury accounts is held for an hour (`HoldedTreasuryAccounts`).

| Public interface | For |
|---|---|
| `IHoldedService` | Reading and refreshing the mirrors (Finance, Expenses, Store, Workgroups, Backdoor); reading one sales document live and the treasury accounts (Store) |
| `IHoldedWrite` | Expense accounts, contacts, documents, payments, bank reconciling and journal entries (Finance, Expenses, Store) |

The caller writes the audit entry, because it knows why it wrote. The API's own rules and quirks are in [Holded-connector.md](Holded-connector.md).

What the code does on purpose, and a change could easily break:

- **A contact is always written whole.** Holded resets every field left out, and gives the contact a new creditor account.
- **Holded has no test company.** A test host must never carry its key.
- **The association's books in Holded begin in 2026.** There is no earlier year to compare with or roll over from.
- **The nightly window counts back from today, not from the newest line we have.** Otherwise an entry backdated to a closed month would never be found. The comparison of totals catches anything older.
- **45 days, 50 notes and 10 re-read accounts a night are chosen to stay inside the call budget.** The limit Holded reports is where it starts charging extra, not our budget.
- **Holded's own totals can leave out unconfirmed entries**, so a mismatch is something to look at, not a failure.
- **Holded's purchase list has no notes and no way to ask for only what changed.** The whole list is read each time, and notes one document at a time, newest first.
- **Only euros are handled.** A document in another currency is logged and its amounts are read as euros.
- **A ledger line is known by its entry's Holded id and its line number, never by the entry number.** Holded gives every new entry the number 0 and numbers it a moment later, so several entries can be 0 at once.
- **`checked` is a manual tick in Holded's ledger**, not bank reconciliation.
- **Holded gives no contra account.** The counterparty is worked out from the other legs of the entry, by sign, because Holded posts a negative amount on its normal side.
- **The sign on the pages is for display only.** Accounts in groups 1 to 5 show debit less credit, 6 to 9 credit less debit. Comparisons use the raw figures.
- **The second in a Stripe feed line's booking time matters.** With the amount, it is the only thing that ties the line to a Stripe payment.
- **Callers refresh a mirror before they act on it.** Booking and paying judge from what Holded has at that moment.
- **Each sync skips when the same one is already running**, instead of waiting.

## Reference

- [Holded connector](Holded-connector.md): how the API behaves
- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
