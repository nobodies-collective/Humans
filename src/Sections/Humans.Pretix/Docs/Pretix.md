<!-- freshness:triggers
  src/Sections/Humans.Pretix/**
  src/Sections/Humans.Tickets.Contracts/ITicketingPlatform.cs
  tests/Humans.Pretix.Tests/**
  deploy/pretix/**
  src/Sections/Humans.Tickets.Contracts/TicketsPlatformAdminNav.cs
-->
<!-- freshness:flag-on-change
  The order id and code, the price check, refunds, erasure, and how far the webhook is trusted.
-->

# Pretix

## Purpose

pretix is an open-source ticketing system, self-hosted (`deploy/pretix/` for Coolify) or rented as pretix Hosted. This section lets Humans use stock pretix as a payment desk: it turns a Tickets order into a pretix order at Humans' exact prices, sends the buyer to pretix's pay page, and reports back what pretix holds.

**What good looks like.** A Humans order and its pretix order always agree on amount, payment and refund state. A retry never makes a second order or a second refund. Nothing in pretix sells on its own: waves, classes, capacity and buyer email stay in Humans.

**Deliberate choices.** Stock pretix, no fork. Two free-price carrier items per event instead of mirroring Humans' catalogue. No names sent to pretix. The webhook is a nudge, never trusted for state. Refunds go through the API, the ticketing platform exception in [Stripe](../../Humans.Stripe/Docs/Stripe.md#invariants), and an exact negative fee stops pretix asking the buyer for refunded money again.

**Out of scope.** pretix's own shop, vouchers, seating, check-in app and mail to buyers; pretixSCAN at the gate (Gate's call); any per-event setting in Humans beyond the event slug.

## Invariants

- **Pretix-1.** pretix charges exactly the lines, tax and currency Humans asked for; when it cannot, the order is refused and nobody can pay it.
- **Pretix-2.** Creating the same order twice gives the same pretix order, never a second one.
- **Pretix-3.** An order whose payment arrives after it expired or was cancelled is reported to Humans as paid.
- **Pretix-4.** Asking pretix for the same refund twice sends the money only once.
- **Pretix-12.** A refund in pretix is never more than the payment has left.
- **Pretix-5.** A refund without a clear answer stays pending until pretix says how it ended.
- **Pretix-6.** A buyer is never asked to pay again for money that was refunded.
- **Pretix-7.** An order that is paid, or whose payment is on its way, cannot be cancelled.
- **Pretix-8.** Humans sends pretix the buyer's email and no names.
- **Pretix-9.** Erasing a buyer clears their email, phone and any names on the pretix order; amounts stay.
- **Pretix-10.** After the post-event hold, all personal data that pretix still keeps about the event is destroyed.
- **Pretix-13.** After the post-event hold, the event's shop in pretix goes offline.
- **Pretix-11.** Buyers get their mail from Humans, never from pretix.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Buyer | Pays on pretix's page |
| Tickets Admin, Board, Admin | See the platform's status page, orders and unsettled refunds, under Tickets |
| Tickets Admin, Admin | Additionally: test the connection |
| pretix | Says that an order changed |

## Negative Access Rules

- A caller without the secret in the webhook address **cannot** make Humans look at an order.
- A webhook **cannot** change an order: Tickets asks pretix for the truth.
- An Admin **cannot** read the token or the secret in Humans; they are only shown as set or missing.
- pretix's token **cannot** reach any event except the ones Humans sells on, because it can refund as well as create orders.

## Concepts

- **Event slug**: the event's short name in pretix, entered in the ticketing settings.
- **Order code**: pretix's code for the order, worked out from the Humans order id.
- **Carrier items**: the two products each pretix event needs, `humans-ticket` (taxed) and `humans-donation` (no tax). They carry Humans' prices and nothing else.
- **Webhook**: pretix's message that an order changed.
- **Shredder**: pretix's own tool for destroying an event's personal data.

## Triggers

- A message from pretix makes Tickets read that order again.

## Architecture

**Owning services:** `PretixPlatform`
**Owned tables:** none; pretix holds its order and Tickets the Humans order
**Caching:** none, because pretix is the truth for the payment

It has no public interface. It implements Tickets' `ITicketingPlatform` with key `pretix`. Its own route is `/Pretix/Webhook`; its admin row leads to Tickets' `/Tickets/Admin/Platforms/pretix`.

### Setting up

`deploy/pretix/bootstrap.py` sets up an event on our own instance; on pretix Hosted the same is done by hand. Each event needs:

- exactly one active free-price item under each carrier name;
- the `returnurl` plugin, so buyers come back to Humans;
- Stripe with the wanted payment methods and **every method fee at zero**;
- all buyer mail, ticket downloads and invoices off;
- the webhook to `https://<humans>/Pretix/Webhook?secret=<secret>` for order and refund actions, `refund.created.externally` and `refund.canceled` included. Without those two, dashboard refunds and chargebacks never arrive.

Settings: `Pretix:BaseUrl`, `Pretix:Organizer`, `PRETIX_API_TOKEN` (order read and write, general event settings write), `PRETIX_WEBHOOK_SECRET`. Fees and payouts come from the Stripe account named `Tickets` in `Stripe:MirrorAccounts`, which must be the account pretix charges into.

What the code does on purpose, and a change could easily break:

- **A refund first lowers the pretix order by a negative fee.** Without it pretix reopens the order and asks the buyer to pay the refunded amount again. The fee comes off only when the refund did not happen.
- **"Refund not available for this payment method" means a person refunds by hand.** The fee stays, so pretix shows exactly the amount owed.
- **pretix never updates a chargeback it recorded.** A won one stays until a person cancels that refund in pretix, which works only while it is unprocessed. So the team leaves a chargeback unprocessed until the dispute is final, cancels it if won and processes it if lost.
- **An inquiry closed by a full refund counts twice**, as refunded and as charged back, until its record is cancelled in pretix.
- **A payment surcharge is logged, not refused.** Refusing would hide a real payment.
- **pretix keeps the old email in its order history, and Stripe billing details on the payment.** Its API cannot remove either; only the shredder can, and only once the event is over and offline.
- **The webhook secret is in the address** because pretix signs nothing. Without a configured secret the webhook answers 503.
- **The token never leaves the configured address**: a page link to another host is refused.

## Reference

- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which other sections it uses
- [Ticket checkout](../../Humans.Tickets/Docs/features/checkout.md): what every platform must do, and reconciliation
- [Stripe](../../Humans.Stripe/Docs/Stripe.md): the exception that lets a platform refund
