<!-- freshness:triggers
  src/Sections/Humans.Stripe/**
  tests/Humans.Stripe.Tests/**
-->
<!-- freshness:flag-on-change
  Re-read the connector-seam invariant (no Stripe.net type on Contracts/) and the key table when this section changes.
-->

# Stripe

## Purpose

Stripe is the one place Humans talks to Stripe, the company that takes our card payments. The Store gets a payment page and a trustworthy answer about who paid. The ticketing platforms get what each payment cost in fees. Finance gets a nightly copy of every Stripe account, to find an order, match a payout to the bank and see money Stripe is holding back.

**What good looks like.** A thin, honest translator. Each question gets an answer, a clear "unknown", or an error: never a silent failure, and never a decision about what a payment means. Finance can explain any difference between Stripe and the bank.

**Deliberate choices.** Humans never pays money out through Stripe, apart from refunding a ticket. Each Stripe account has its own key, which can do only what Humans needs. Our copy is read-only and rebuilt every night.

**Out of scope.** Payouts and chargebacks (a person, in the Stripe dashboard), recording payments and issuing invoices (Store), selling and refunding tickets (Tickets and Box Office), and booking Stripe money in Holded (Finance).

## Invariants

### Money

- **Stripe-1.** Humans never sends money out through Stripe, except a ticketing platform refunding one paid ticket order, for at most what its tickets cost.
- **Stripe-2.** Production never holds a full secret Stripe key, only restricted keys, a read-only organization key or test-mode keys.
- **Stripe-14.** Only the Stripe key for ticketing may have permission to send refunds.
- **Stripe-15.** No Stripe key may have permission to make a payout or a transfer.
- **Stripe-3.** Repeating a payment attempt gives back the same payment page.
- **Stripe-16.** A replaced payment page is closed before the new one is made, so a buyer cannot pay both.
- **Stripe-4.** If the earlier payment page was already paid, no new one is made.
- **Stripe-5.** A payment that is not in euros, or does not state its currency, is refused and never turned into euros.

### Answers

- **Stripe-6.** A Stripe message about a payment is believed only if its signature is valid and nothing in the message is missing.
- **Stripe-8.** A fee Stripe cannot confirm is reported as unknown.
- **Stripe-9.** A fee that cannot be read never holds up a paid order.

### The copy

- **Stripe-10.** Humans' copy of a Stripe account is replaced completely or not at all.
- **Stripe-17.** When updating the copy of one Stripe account fails, the copies of the other accounts are not affected.
- **Stripe-11.** An incomplete answer from Stripe fails that account's update instead of being stored.
- **Stripe-12.** Totals add up euros only; amounts in other currencies are shown and flagged, never summed.
- **Stripe-13.** Card and address details are never stored.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board | Read the `/Stripe` pages |
| FinanceAdmin, Admin | All Board capabilities. Additionally: refresh the copy with Sync now |

## Negative Access Rules

- Nobody but Finance Admin, Board and Admin **can** open a `/Stripe` page.
- The Board **cannot** refresh Humans' copy of the Stripe accounts.
- Finance and Board **cannot** export buyers' names and emails in bulk from the Stripe pages, only see the rows that match a search.
- Finance and Board **cannot** issue a refund, payout or chargeback from the Stripe pages in Humans.
- The Stripe section **cannot** decide what a payment means; the Store and Tickets decide that.
- The Stripe section **cannot** change an order; only the Store and Tickets can.

## Concepts

- **Stripe account**: one merchant account. There is one each for tickets, the Store, buses and ICE.
- **Payment page**: a page hosted by Stripe for one order. Stripe calls it a Checkout Session.
- **Webhook**: the signed message Stripe sends when a payment page is paid, fails or expires.
- **Mirror**: our nightly copy of each account's movements, payouts and balance.
- **Balance transaction**: one line of a Stripe account's ledger.
- **Risk reserve**: money Stripe holds back for a while in case of chargebacks.
- **Payout minimum balance**: an amount we ask Stripe to leave in the account at each payout, such as the Store's deposits.

## Triggers

- **Every night**, Humans copies each Stripe account again.
- **A Stripe account that fails to copy** keeps its old copy, shows the error and makes the nightly job fail.
- **At start-up**, Humans tries the ticketing and Store keys for Stripe once, and logs a warning if one is missing or lacks a permission.
- **A failed check of the Stripe keys** at start-up never stops the app.
- **Starting a preview environment** registers its own Store webhook at Stripe.
- **Starting a preview environment** removes the Store webhooks of closed pull requests.
- **A data export** holds every payment whose buyer email is one of the member's verified addresses.
- **Erasing a member** keeps their payments in Humans' copy of Stripe, because the law requires financial records to be kept.

## Architecture

**Owning services:** `StripeService` (live calls), `StripeMirrorService` (the nightly copy and its pages), `StripeStartupSmokeService` (key check), `StoreWebhookRegistrationService` (preview webhooks)
**Owned tables:** `stripe_balance_transactions`, `stripe_payouts`, `stripe_balances`, `stripe_sync_states`, all rebuilt from Stripe
**Caching:** none; a live call exists to see what Stripe says at that moment.

| Public interface | For |
|---|---|
| `IStripeService` | Payment pages, webhooks, charges and refunds (Store); account ledger, fees and key check (Box Office, Pretix, HiEvents) |
| `IStripeMirrorService` | Balances and activity from the copy (Finance) |

| Key | Used for | Set where |
|---|---|---|
| `STRIPE_TICKETS_KEY` | Box Office payments and refunds | QA, production |
| `STRIPE_STORE_KEY` | Store payment pages | QA, production |
| `STRIPE_STORE_WEBHOOK_SECRET` | Checking the Store webhook's signature | QA, production; previews make their own |
| `STRIPE_STORE_WEBHOOK_REGISTRAR_KEY` | Registering preview webhooks | Previews only, **never** QA or production |
| `STRIPE_ORG_READ_KEY` | Reading every mirrored account without its own key | QA, production |
| `STRIPE_ICE_READ_KEY` | Reading ICE | QA, production |

The permissions of each key are at `/Debug/Configuration`. The mirrored accounts are listed under `Stripe:MirrorAccounts` in the app settings.

What the code does on purpose, and a change could easily break:

- **The organization key** needs a `Stripe-Context` header naming the account and a pinned `Stripe-Version`, and cannot list the accounts. That is why the list is in the settings.
- **ICE is run by an outside platform that refuses the organization key**, so it has its own.
- **The key check proves only that a permission is there**, not that no other is.
- **Stripe links movements only to automatic payouts.** On an account with manual payouts, such as Tickets, a payout's contents cannot be listed.
- **A reserve and its release are created together** and each counts from its available date, so what is held on a day is a running sum, not a list of open holds.
- **The payout minimum is held and released in the same second** around each payout. Only the last hold's amount means anything.
- **Repeating an attempt replays Stripe's first answer**, with its old status, so the page is read again.
- **Stripe's payment search trails by up to a minute.** A payment just made may not be found.
- **Buyers may pay in their own currency** (Adaptive Pricing). Only the amount in our currency is used.
- **A missing `has_more` must fail the read.** The SDK turns it into "no more pages", which would drop part of the ledger.
- **Reads for the copy wait and retry when Stripe limits us**, three times at most.
- **A preview deletes its own old webhook last**, just before making the new one, so an interruption cannot leave it without one.
- **Inside this section `Stripe.X` means the section, not the SDK.** Use plain type names or `global::Stripe.X`.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [the mirror](features/stripe-mirror.md)
