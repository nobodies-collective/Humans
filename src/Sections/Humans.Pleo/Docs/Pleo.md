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

- **Pleo-11.** Humans only reads from Pleo and never changes anything there.
- **Pleo-1.** Every Pleo amount is the euro amount that Pleo reports, also for a purchase in another currency.
- **Pleo-12.** Cardholders are kept by name and code only, and are not linked to members.
- **Pleo-6.** An entry without a known category is shown as such, never guessed.
- **Pleo-7.** A category that a person chose stands over what Pleo says.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board | Read every `/Pleo` page and receipt |
| FinanceAdmin, Admin | All Board capabilities. Additionally: Sync now, and link, unlink or add a category |

## Concepts

- **Entry**: one line of the Pleo wallet. Kinds: money loaded in, card purchase, Pleo's own fee, and out-of-pocket. Anything else is **unclassified**.
- **Spend**: completed purchases, fees and out-of-pocket entries, less refunds.
- **Category**: Pleo's label on a purchase, linked here to a Holded account.
- **Unmapped**: spend whose category has no Holded account.
- **Reconciliation strip**: money in less spend, compared with Pleo's own balance.

## Triggers

- **A data export** says that Humans keeps card spending that is not in the file, and whom to ask about it.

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
