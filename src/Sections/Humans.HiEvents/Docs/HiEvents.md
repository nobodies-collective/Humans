<!-- freshness:triggers
  src/Sections/Humans.HiEvents/**
  src/Sections/Humans.Tickets.Contracts/ITicketingPlatform.cs
  tests/Humans.HiEvents.Tests/**
-->
<!-- freshness:flag-on-change
  How Hi.Events states map to ours, refunds, erasure, the hidden products, and the webhook signature.
-->

# HiEvents

## Purpose

Hi.Events is an open-source event ticketing platform. This section lets Humans use the Nobodies fork of it (`peterdrier/Hi.Events`, `docker/coolify/` there for Coolify) as a payment desk: it creates a reserved Hi.Events order at Humans' exact prices, sends the buyer to Hi.Events' Stripe pay page, and reports back what Hi.Events holds.

**What good looks like.** A Humans order and its Hi.Events order always agree on amount, payment and refund state. Reconciliation's platform side cannot see unpaid orders, because Hi.Events' order list leaves out reserved and abandoned ones. A retried create or refund never doubles. Hi.Events sends buyers nothing, and nothing sells on its public event page.

**Deliberate choices.** A small fork patch (checkout endpoint, refund idempotency, anonymize) instead of per-person promo codes, since stock Hi.Events takes a caller price only for donations. One hidden `TICKET` and one hidden `GENERAL` carrier product per event instead of mirroring Humans' catalogue. Erasure anonymizes the whole order, because Hi.Events copies the buyer's email onto every holder's attendee record.

**Out of scope.** Hi.Events Cloud (it lacks the fork's endpoint), Hi.Events' own catalogue, promo codes, seating, box office, admission and buyer mail; any per-event setting in Humans beyond the event id.

## Invariants

- **HiEvents-1.** Hi.Events charges exactly the lines and currency Humans asked for; otherwise the order is refused.
- **HiEvents-2.** Creating the same order twice gives the same Hi.Events order, never a second one.
- **HiEvents-3.** Asking Hi.Events for the same refund twice sends the money only once.
- **HiEvents-10.** The answer to a repeated refund request is always the outcome of that same refund.
- **HiEvents-4.** An order in Hi.Events whose payment arrives after it expired or was cancelled is reported to Humans as paid.
- **HiEvents-11.** A payment that arrives after its Hi.Events order expired or was cancelled is kept, not sent back.
- **HiEvents-5.** An order that is paid, or whose payment is on its way, cannot be cancelled.
- **HiEvents-6.** Nothing sells on Hi.Events' public event page: Humans refuses to sell while a product there is visible.
- **HiEvents-7.** Buyers and holders get their mail from Humans, never from Hi.Events.
- **HiEvents-8.** Erasing one person removes the personal data of everybody on their Hi.Events order, because all of them carry the buyer's email there.
- **HiEvents-12.** Amounts, states and dates of a Hi.Events order stay when somebody on the order is erased.
- **HiEvents-9.** A list of Hi.Events orders that could not be read completely is an error, never a shorter list.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Buyer | Pays on Hi.Events' page |
| Tickets Admin, Board, Admin | See the platform's status page, orders and unsettled refunds, under Tickets |
| Tickets Admin, Admin | Additionally: test the connection |
| Hi.Events | Says that an order changed |

## Negative Access Rules

- A webhook without a valid signature **cannot** make Humans look at an order.
- A webhook **cannot** change an order: Tickets asks Hi.Events for the truth.
- An Admin **cannot** read the key or the secret in Humans; they are only shown as set or missing.

## Concepts

- **The fork**: Nobodies' version of Hi.Events, which takes a price from Humans and makes a repeated refund safe. The standard one does neither.
- **Carrier products**: the two hidden products each event needs, one `TICKET` and one `GENERAL` for donations. They carry Humans' prices and nothing else.
- **Event id**: the event's number in Hi.Events, entered in the ticketing settings.

## Triggers

- A message from Hi.Events makes Tickets read that order again.

## Architecture

**Owning services:** `HiEventsPlatform`
**Owned tables:** none; Hi.Events holds its order and Tickets the Humans order
**Caching:** none, because Hi.Events is the truth for the payment

It has no public interface. It implements Tickets' `ITicketingPlatform` with key `hievents`. Its own route is `/HiEvents/Webhook`; its admin row leads to Tickets' `/Tickets/Admin/Platforms/hievents`.

### Setting up

Each event must be live, with exactly one `TICKET` and one `GENERAL` product, both hidden and without taxes or fees, and offline payment off. The webhook goes on the order events.

Settings: `HiEvents:ApiUrl` (ends in `/api`), `HiEvents:AppUrl` (optional, for links), `HIEVENTS_API_KEY` (a user who can edit the event, see financials and refund), `HIEVENTS_WEBHOOK_SECRET`. Fees and payouts come from the Stripe account named `Tickets` in `Stripe:MirrorAccounts`, which must be the account the fork charges into.

What the code does on purpose, and a change could easily break:

- **Only the fork works.** Hi.Events Cloud and the standard version fail the connection test.
- **The fork's own Stripe webhook must carry `payment_intent.processing` and the `charge.dispute.*` events.** Without them slow bank payments are cancelled when the hold ends, and chargebacks never arrive.
- **The order list leaves out unpaid orders**, so reconciliation shows an open order as missing there.
- **A refund answer of 422 always means it did not happen.** Any unclear answer leaves the refund pending.
- **An inquiry, or a dispute Stripe settles as a refund, is not a chargeback**; any other dispute counts until won.
- **Hi.Events does not give the payment's id**, so the fee is found by searching Stripe, which can lag a minute. An unknown fee never holds up a paid order.
- **Erasing leaves the customer record at Stripe**, which keeps it as payment processor.
- **Catalan buyers get the pay page in Spanish**, because Hi.Events has no Catalan.
- **Without a configured secret the webhook answers 503**; a bad signature gets 401.

## Reference

- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which other sections it uses
- [Ticket checkout](../../Humans.Tickets/Docs/features/checkout.md): what every platform must do, and reconciliation
- [Stripe](../../Humans.Stripe/Docs/Stripe.md): the exception that lets a platform refund
