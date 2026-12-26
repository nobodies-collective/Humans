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

### The copies

- **Holded-1.** A copy is never silently short: if Holded cannot be read completely, the last good copy stays and the page shows the error and its age.
- **Holded-2.** A line, document or contact that Holded no longer has disappears from our copy too.
- **Holded-3.** After every ledger sync the total of each account that is not archived is compared with Holded's, and an account that still disagrees is shown as a mismatch.
- **Holded-4.** A purchase document counts as approved only when Holded says it is not a draft.
- **Holded-5.** On the Holded pages, a plus means the association's money went up and a minus means it went down.
- **Holded-6.** Every call that Holded answers is counted.
- **Holded-12.** Only the Holded section calls Holded.

### Changing things in Holded

- **Holded-7.** A Holded contact is never updated with only some of its fields, because Holded resets every field left out and gives the contact a new creditor account.
- **Holded-8.** A name or IBAN is changed only on a contact that carries the creditor account the caller expects.
- **Holded-9.** A payment or journal entry Holded accepted is never reported as failed, even when its id cannot be read, so nobody sends it twice.
- **Holded-10.** An issued invoice is never edited; it is corrected with a corrective invoice (*factura rectificativa*).

### Personal data

- **Holded-11.** An error shown or logged here never contains a full IBAN.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board | Read every `/Holded` page and the read-only assistant tools |
| FinanceAdmin, Admin | All Board capabilities. Additionally: Sync now, full resync, and refresh the usage figure |

## Negative Access Rules

- Nobody but Finance Admin, Board and Admin **can** open a `/Holded` page.
- Board **cannot** start a sync.
- The `/Holded` pages and assistant tools **cannot** change anything in Holded's books.

## Concepts

- **Mirror**: our copy of part of Holded. Holded stays the source; a mirror can always be rebuilt.
- **Ledger line**: one leg of a journal entry in Holded's daybook.
- **Chart**: the list of accounts with Holded's own totals.
- **Purchase document**: a bill or claim owed by us. **Sales document**: an invoice or simplified invoice we issue.
- **Treasury account**: a bank or payment-gateway account in Holded, each with its own **bank feed**.
- **Mismatch**: an account whose lines do not add up to Holded's total.
- **Monthly call budget**: how many API calls our plan allows, about 2,000.

## Triggers

- **Every night** purchase documents, contacts and the last 45 days of the ledger are copied from Holded.
- **A failed part of the nightly Holded copy** does not stop the other parts.
- **A failed part of the nightly Holded copy** makes the whole job count as failed.
- A nightly part skipped because another sync was running is written to the audit log and shown on `/Holded`.
- The bank feed is copied whenever Finance or the Store is about to act on it.
- Records of API calls are deleted after the app-wide retention period.
- **Exporting or erasing a member's data** does nothing in the Holded section, because its copies are not linked to members.
- **A data export** gets the names, IBANs and addresses in the Holded copies from Finance, because Finance knows which member they belong to.

## Architecture

**Owning services:** `Service` (the mirrors, their syncs and the pages), `HoldedWrite` (changes other sections ask for), `HoldedNightlySync` (the nightly run)
**Owned tables:** `holded_ledger_lines`, `holded_accounts`, `holded_purchase_docs`, `holded_bank_movements`, `holded_contacts`, `holded_sync_states`, `holded_api_calls`
**Caching:** the mirror tables are the cache; nothing is held in memory.

| Public interface | For |
|---|---|
| `IHoldedService` | Reading and refreshing the mirrors (Finance, Expenses, Store, Workgroups, Backdoor); reading one sales document live (Store) |
| `IHoldedWrite` | Expense accounts, contacts, documents, payments, bank reconciling and journal entries (Finance, Expenses, Store) |

The caller writes the audit entry, because it knows why it wrote. The API's own rules and quirks are in [Holded-connector.md](Holded-connector.md).

What the code does on purpose, and a change could easily break:

- **Holded has no test company.** Demo data and test hosts must never reach it.
- **The association's books in Holded begin in 2026.** There is no earlier year to compare with or roll over from.
- **The nightly window counts back from today, not from the newest line we have.** Otherwise an entry backdated to a closed month would never be found. The comparison of totals catches anything older.
- **45 days, 50 notes and 10 re-read accounts a night are chosen to stay inside the call budget.** The limit Holded reports is where it starts charging extra, not our budget.
- **Holded's own totals can leave out unconfirmed entries**, so a mismatch is something to look at, not a failure.
- **Holded's purchase list has no notes and no way to ask for only what changed.** The whole list is read each time, and notes one document at a time, newest first.
- **Only euros are handled.** A document in another currency is logged and its amounts are read as euros.
- **The entry id is shared by all lines of an entry**, so a line is known by entry number and line number.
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
