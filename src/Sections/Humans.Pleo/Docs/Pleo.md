<!-- freshness:triggers
  src/Sections/Humans.Pleo/**
-->
<!-- freshness:flag-on-change
  The sign rules (totalBillValue first, family only as fallback), the reconciliation strip, and that the sweep never
  deletes, unlinks or changes a hand-linked pleo_categories row.
-->

# Pleo

## Purpose

Pleo is the company behind the association's payment cards. This section keeps a copy of everything that happens in our Pleo wallet, so Finance can see what was spent, by whom and on what, and book it in Holded.

**What good looks like.** Money in, less money spent, equals the balance Pleo shows, to the cent. Every purchase has a category that says which Holded account it belongs to, and a receipt. Anything that does not fit is counted and visible.

**Deliberate choices.** Humans only reads from Pleo and never changes anything there. When an entry has no known category or is of a kind we have not seen, it is shown as such and never guessed. A choice a person made about a category stands over what Pleo says.

**Out of scope.** Booking card spend in Holded (Finance), expenses people paid themselves (Expenses), and giving out cards or setting limits, which is done in Pleo.

## Invariants

### Amounts

- **Pleo-1.** Every Pleo amount is the euro amount that Pleo reports, also for a purchase in another currency.
- **Pleo-14.** A refund lowers the total spending.
- **Pleo-2.** An entry without a euro amount is left out of the totals and counted beside them.
- **Pleo-3.** Pending entries are listed but never counted.
- **Pleo-4.** An entry of an unknown kind is never guessed: it is listed and counted apart.
- **Pleo-5.** Spending per account plus spending without an account equals total spending.

### Categories

- **Pleo-6.** A Pleo entry is marked as unmapped if its category is missing or has no Holded account.
- **Pleo-7.** A category that a person linked, unlinked or added is never changed by the nightly copy.
- **Pleo-8.** The nightly copy never deletes or unlinks a category.
- **Pleo-9.** Every change to a category is audited, because it decides where spending is booked.

### The copy

- **Pleo-10.** When a Pleo sync fails, the previous data is kept.
- **Pleo-15.** When a Pleo sync fails, the error is shown.
- **Pleo-11.** Humans never changes anything in Pleo.
- **Pleo-12.** Only the name and code of a Pleo cardholder are copied, never the email or phone number.
- **Pleo-16.** A Pleo cardholder is not linked to any member.
- **Pleo-13.** Receipts are shown from Pleo and never stored in Humans.
- **Pleo-17.** A receipt is shown only for an entry that was copied from Pleo.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board | Read every `/Pleo` page and receipt |
| FinanceAdmin, Admin | All Board capabilities. Additionally: Sync now, and link, unlink or add a category |

## Negative Access Rules

- Nobody but Finance Admin, Board and Admin **can** open a `/Pleo` page or a receipt.
- Board **cannot** sync, or link, unlink or add a category.

## Concepts

- **Entry**: one line of the Pleo wallet. Kinds: money loaded in, card purchase, Pleo's own fee, and out-of-pocket. Anything else is **unclassified**.
- **Spend**: completed purchases, fees and out-of-pocket entries, less refunds.
- **Category**: Pleo's label on a purchase, linked here to a Holded account.
- **Unmapped**: spend whose category has no Holded account.
- **Reconciliation strip**: money in less spend, compared with Pleo's own balance.

## Triggers

- **Every night** the wallet is copied from Pleo again.
- **Every night** new categories are linked to the Holded account that Pleo has for them.
- **A failed nightly Pleo copy** makes the job fail, and the next night tries again.
- **A data export** says that it holds no card spending, and whom to ask.
- **Erasing a member** leaves card spending as it is, because the law requires accounting records.

## Architecture

**Owning services:** `Service`
**Owned tables:** `pleo_entries`, `pleo_employees`, `pleo_accounts`, `pleo_balances`, `pleo_sync_states`, `pleo_categories`
**Caching:** the first four tables are a copy of Pleo, replaced every night; `pleo_categories` is ours.

| Public interface | For |
|---|---|
| `IPleoService` | Settled entries, the wallet balance and one receipt file (Finance) |

What the code does on purpose, and a change could easily break:

- **`totalBillValue` is signed and in euros; `transactionValue` never has a sign.** A card refund arrives as a `CARD_PURCHASE` with a positive bill value.
- **An entry's `accountId` is a category id**, despite its name.
- **Our Pleo key may write.** Nothing here does.
- **Cardholders come from `/v2/employees`, former ones included.** The `/v1` paths refuse our key, and without former cardholders old spending loses its name.
- **Pleo's account search refuses the company as a query parameter**; it goes in the body.
- **Pleo has no webhook for an entry**, only for exports and vendors, so the copy asks every night.
- **Receipt links are signed and expire**, so each is fetched when shown. Only `https` addresses under `pleo.io` are followed, without our key, and anything but an image or PDF is served as a download.
- **Pages do not link into Pleo's app**: no stable address is known.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
