<!-- freshness:triggers
  src/Sections/Humans.BoxOffice/**
  src/Sections/Humans.Tickets.Contracts/ITicketingPlatform.cs
  src/Sections/Humans.Tickets.Contracts/TicketsPlatformAdminNav.cs
  src/Sections/Humans.Tickets/Views/Tickets/Admin/Sales/Index.cshtml
  src/Sections/Humans.Stripe/Docs/Stripe.md
  tests/Humans.BoxOffice.Tests/**
-->
<!-- freshness:flag-on-change
  How Stripe states map to ours, refunds and their limit, and how far the webhook is trusted.
-->

# BoxOffice

## Purpose

Box Office is the option with no outside ticketing platform at all: Humans sells, and Stripe only takes the card, Klarna or
iDEAL payment on its hosted page and refunds it. It needs no container to run, only a Stripe account kept for tickets.

**What good looks like.** Every Checkout Session matches one Humans order to the cent, every state Stripe can put a
payment in (3-D Secure, a debit settling for days, a failed debit, a chargeback, a refund made in the dashboard)
reaches Tickets, and a repeated call never charges or refunds twice. What Stripe charged, refunded, kept as fees
and paid out to the bank reconciles against Humans' orders per period, with a drill-down where the two differ.

**Deliberate choices.** The shared `STRIPE_TICKETS_KEY` and its own webhook on the ticket
Stripe account, apart from the Store's Stripe integration. API refunds are allowed here as the one money-out exception.
This section stores nothing: every order, refund, ticket and timeline entry lives in Tickets, the same for all three platforms.

**Out of scope.** Stripe products, prices, coupons and invoices; erasing data inside
Stripe, which keeps it as the payment processor.

## Invariants

- **BoxOffice-1.** Stripe charges exactly the order's lines, in euro only.
- **BoxOffice-2.** Asking twice for the same order or the same refund never charges or refunds twice.
- **BoxOffice-3.** A refund goes only against the order's own payment.
- **BoxOffice-10.** A refund is never more than what is left of the order's payment.
- **BoxOffice-4.** A refund counts as failed only when Stripe clearly turned it down; anything unclear stays pending.
- **BoxOffice-5.** A refund counts as refunded only after the money goes back, also when it was made in Stripe's dashboard.
- **BoxOffice-9.** While a refund is pending, its amount cannot be refunded again (Tickets-16).
- **BoxOffice-6.** An order is cancelled only once Stripe confirms nobody can pay it anymore.
- **BoxOffice-7.** The money of a dispute counts as charged back from the moment the dispute opens, until it is won.
- **BoxOffice-11.** An inquiry at Stripe does not count as a chargeback.
- **BoxOffice-8.** Humans keeps no card or bank details; Stripe holds them.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Buyer | Pays on Stripe's page |
| Tickets Admin, Board, Admin | See the platform's status page, orders and unsettled refunds, under Tickets |
| Tickets Admin, Admin | Additionally: test the connection |
| Stripe | Says that a payment changed |

## Negative Access Rules

- A webhook without Stripe's signature **cannot** make Humans look at an order.
- A webhook **cannot** change an order: Tickets asks Stripe for the truth.
- An Admin **cannot** read the key or the secret in Humans; they are only shown as set or missing.
- Humans **cannot** erase a buyer from Stripe's records, which Stripe keeps as payment processor.

## Concepts

The words are in the [glossary](CONTEXT.md).

## Triggers

- A message from Stripe makes Tickets read that order again.

## Architecture

**Owning services:** `BoxOfficePlatform`
**Owned tables:** none; Stripe holds the payment and Tickets the order
**Caching:** none, because every call exists to see Stripe's current state

It has no public interface. It implements Tickets' `ITicketingPlatform` with key `boxoffice`. Its own route is `/BoxOffice/StripeWebhook`; its admin row leads to Tickets' `/Tickets/Admin/Platforms/boxoffice`.

### Setting up

| Setting | For |
|---|---|
| `STRIPE_TICKETS_KEY` | Restricted key on the ticket account: write Checkout Sessions and Refunds, read PaymentIntents, Charges and Disputes. Without it nothing sells here |
| `STRIPE_BOXOFFICE_WEBHOOK_SECRET` | Signing secret of the webhook. Without it Humans learns outcomes only when the buyer returns or at the next check |

The webhook needs `checkout.session.completed`, `checkout.session.async_payment_succeeded`, `checkout.session.async_payment_failed`, `checkout.session.expired`, `charge.refunded`, `refund.updated`, `refund.failed`, `charge.dispute.created`, `charge.dispute.closed`, `charge.dispute.funds_withdrawn` and `charge.dispute.funds_reinstated`. Fees and payouts are read through the `Tickets` entry in `Stripe:MirrorAccounts`. Payment methods are switched on in Stripe's dashboard.

What the code does on purpose, and a change could easily break:

- **The Stripe account sells tickets only.** Reconciliation lists every payment page on it, so anything else sold there shows as a difference.
- **A repeated refund looks for the earlier one first.** Otherwise the limit would refuse a refund whose answer was lost.
- **Stripe's own refunded total counts refunds that are still pending**, so the refunds are added up one by one.
- **Free ticket lines never reach Stripe.** The number of tickets travels in the payment page's metadata, for reconciliation.
- **A finished page that is not paid cannot be closed**: the money may still arrive, so it reads as a payment on its way.
- **A payment page lives between 31 minutes and 23 hours**, inside Stripe's own limits.
- **The connection test cannot check the refund permission** without refunding.
- **A bad signature gets 400**, so a wrong secret shows as failed deliveries in Stripe; without a key or secret the webhook answers 503.

## Reference

- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which other sections it uses
- [Ticket checkout](../../Humans.Tickets/Docs/features/checkout.md): what every platform must do, and reconciliation
- [Stripe](../../Humans.Stripe/Docs/Stripe.md): the exception that lets a platform refund
