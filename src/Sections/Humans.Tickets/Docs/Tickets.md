<!-- freshness:triggers
  src/Sections/Humans.Tickets/**
  src/Sections/Humans.Tickets.Contracts/**
  src/Sections/Humans.TicketTailor/**
  src/Sections/Humans.Onboarding/Controllers/WelcomeController.cs
  src/Sections/Humans.Scanner/Controllers/ScannerController.cs
  src/Sections/Humans.Gate/Services/GateService.cs
  tests/Humans.Web.Tests/Architecture/TicketVendorPortArchitectureTests.cs
-->
<!-- freshness:flag-on-change
  Who may buy and at what price, refunds, resale, chargebacks, ticket validity at the gate, ticket access and erasure, participation, and historical ticket reporting.
-->

# Tickets

## Purpose

Tickets answers who may come to the event, what they paid, and how the money reconciles. Humans decides who may buy each ticket and at what price, owns the order and the named ticket, and uses a ticketing platform (Box Office on Stripe, pretix or Hi.Events) to take payments and issue refunds. The platforms are interchangeable behind one port, so the collective can switch platform without moving its rules.

**What good looks like.** A member buys at their own price in a few clicks and gets a ticket with a QR code. Every ticket names a person, and the gate admits exactly the tickets Humans issued and still holds valid. The ticketing team can find any order, see its whole history, refund it and run the resale queue without opening the platform's dashboard. Every cent our side recorded matches what the platform says it charged, refunded, lost to chargebacks, kept as fees and paid out, per period, and a difference can be drilled into.

**Deliberate choices.** Prices are computed in Humans and sent as exact amounts; a platform never discounts or adds a fee. Tickets are named and never renamed by a holder; where resale is on, a ticket is resold through Humans' resale queue, which voids it and issues a new one. The ticketing team may correct a holder's legal name or, as the exception, move a full price ticket to another person; moving a class priced ticket is an Admin override. A signed-out buyer signs in before paying; there is no guest checkout. Platform connection settings are server configuration, never stored in Humans; the per-event platform choice is part of the event's ticketing settings. Every order step lands on an append-only timeline. Schemes another organisation running Humans may not use are per-event switches in the ticketing settings: resale, tickets for others, donations, the mailing-list opt-in and companion tickets. Which child ticket types and donation purposes exist is per-event configuration too. Resale opens by hand, never on a threshold, and a directed resale link has no expiry.

**Out of scope.** Signing anything at checkout or at the gate, and any use of Consent for ticketing. Manual IBAN payment. Discount codes in Humans' own checkout (Ticket Tailor still makes them for Campaigns). Orders that bypass Humans' price rule. The admission record itself, which is Gate's.

## Invariants

- **Tickets-4.** The payment platform charges exactly what Humans says, or nothing is sold.
- **Tickets-1.** A buyer pays the best price they qualify for; a ticket for another adult costs the public price.
- **Tickets-6.** A person holds at most one adult or companion ticket per event.
- **Tickets-51.** A buyer can buy for another adult only if that person already has an account, with a legal name and a verified address.
- **Tickets-54.** For a child, Humans records only the name and the ticket type.
- **Tickets-10.** A buyer accepts the event's ticket rules before they can buy.
- **Tickets-11.** The part of a VIP ticket above the ticket price is a donation, without VAT.
- **Tickets-12.** A paid order stays paid, each of its tickets is issued exactly once, and asking a payment platform twice never moves money twice.
- **Tickets-15.** An order's refunds never add up to more than its tickets cost, less what the buyer's bank took back; donations are not refunded.
- **Tickets-17.** A refund or a chargeback never voids a ticket by itself.
- **Tickets-21.** The resale queue sells the oldest offer first, at the current public price less the buyer's discounts.
- **Tickets-22.** A holder can never rename a ticket; in a resale the buyer gets a new ticket and the old one stops working.
- **Tickets-71.** When an adult ticket is resold, its child and companion tickets are refunded with it.
- **Tickets-72.** A refund goes back the way the ticket was paid.
- **Tickets-30.** Every change to an order or its tickets is on the order's timeline, which is never edited and holds no names or emails.
- **Tickets-36.** Erasing a member voids their tickets and removes their data at the payment platform and their children's names; amounts and dates stay.
- **Tickets-37.** After the post-event hold, the platform is asked to erase what it still keeps about the event's buyers.
- **Tickets-42.** Money taken on a payment platform is compared with Humans' orders every day, and a difference is mailed to the ticketing team until it is settled.
- **Tickets-9.** No order starts that would put the event over capacity.
- **Tickets-33.** Only the person named on a ticket counts as having one, not whoever paid.
- **Tickets-94.** Buyers get their mail from Humans, never from the payment platform.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Signed-out visitor | See what is on sale at the public price, ask for a sign-in link, and see an attendance forecast they have the link to |
| Any signed-in human | Buy tickets, see and cancel their own unpaid order, see their tickets and QR codes, offer a ticket for resale and invite buyers, ask for a companion ticket, say they are not attending and take that back |
| Board | Read orders, attendees, refunds, resale, reports, settings, reconciliation, the gate terminal's status and who is onsite |
| Tickets Admin | All Board capabilities. Additionally: ticketing settings, setting the attendance forecast by hand, opening and pausing resale, refunds, voids, renames, companion tickets, resending emails, the post-event hold, attendee, order and accountant downloads, contact import, the gate terminal password, and issues filed on Tickets |
| Admin | All Tickets Admin capabilities. Additionally: overrides, cancelling an event, the donor list, and the participation import |
| Gate terminal account | The Gate pages only; it has no role |

## Concepts

- **Ticketing settings**: how one event sells: platform, sales mode (closed, early sales, open, resale only), capacity, price waves, price rules, VIP totals, child ticket types, donation purposes, ticket rules and switches.
- **Wave**: a public price that holds until a date; the last one holds until sales close.
- **Price rule**: what a grant is worth at checkout: a **class price**, a **discount**, a **wave pin** or **early access**.
- **Order**: everything one **buyer** pays for at once. **Ticket**: what the gate scans; the person it names is its **holder**.
- **Companion ticket**: a free ticket for someone who comes with a holder, for example as a carer.
- **Payment on its way**: the buyer finished paying with a method that settles later, such as a bank debit.
- **Post-event hold**: the days after an event's strike in which ticket data is kept for disputes; 30 unless the ticketing team sets another number.
- **Historical orders**: what was sold through Ticket Tailor. They count in reports, never as a ticket for the current event. Ticket Tailor still makes the discount codes for Campaigns.
- **Attendance forecast**: the fewest and most people an event is expected to end up with, one range per day. A range **set by hand** replaces the calculated one from that day until it is removed.

## Triggers

None.

## Architecture

**Owning services:** `TicketCheckoutService` (orders, tickets, refunds, resale, companions, cancellation), `TicketReconService` (reconciliation), `TicketGateLookup` (what the gate may admit), the delivery services (emails, QR codes, invitations), `TicketQueryService` (reports, holdings, export and erasure), `EventParticipationService` (participation), `TicketForecastService` (attendance forecast), `AttendeeContactImportService` (contacts from old orders), `TicketVendorGateway` (the only user of Ticket Tailor)
**Owned tables:** `ticket_sales_events`, `ticket_checkout_orders`, `ticket_checkout_tickets`, `ticket_checkout_refunds`, `ticket_checkout_order_events`, `ticket_resale_offers`, `ticket_companion_requests`, `ticket_event_participations`, `ticket_settings`, `ticket_forecasts`, `ticket_forecast_snapshots`, and the archive of Ticket Tailor sales: `ticket_orders`, `ticket_attendees`, `ticket_sync_states`, `ticket_transfer_requests`
**Caching:** historical orders are held in memory, and each person's holdings for five minutes. Checkout orders are always read live.

| Public interface | For |
|---|---|
| `ITicketService` | Orders, holdings and participation (Users, Budget, Finance, Shifts, Camps, Teams, Surveys, MailingList, Gate, Scanner, Agent, Debug) |
| `ITicketWrite` | Recording and undoing an arrival (Gate) |
| `ITicketGateLookup` | Which tickets the gate may admit (Gate) |
| `ITicketDiscountCodes` | Making Ticket Tailor codes (Campaigns) |
| `ITicketingPlatform` | Taking payment and refunding; implemented by BoxOffice, Pretix and HiEvents |
| `ITicketingPlatformEvents` | How those sections say an order changed |
| `ITicketVendorService` | The Ticket Tailor connection; implemented by TicketTailor, used only here |
| `ITicketsBuyBanner` | A banner on the buy page (YoungAdult) |
| `TicketsPlatformAdminNav` | The admin menu row of each payment platform |

What the code does on purpose, and a change could easily break:

- **A webhook is only a nudge.** Tickets reads the platform again, and one conditional update moves the order to paid, so of several callers seeing the same payment only one issues tickets.
- **A refund is saved before the platform is called**, and its id is the platform's idempotency key. That is what makes a retry safe.
- **Every ticket write goes through `TicketCheckoutService`**, which refreshes the holder's participation and cached holdings. A write past it can let an account be deleted while its ticket still works.
- **Holdings never fall back to the order's buyer.** That would show a buyer other people's tickets as their own.
- **The switches are stored as JSON.** A switch missing from old settings reads as the .NET default, so a new one must default to off or be nullable.
- **Some stored names are older than our words** (`BackendKey`, `SalesEventId`, `DisputedMinor`). The [data model](data-model.md) lists them.
- **The Early Entry date on a holder's ticket is the viewer's own.** The Scanner card shows the scanned person's instead, on purpose.
- **The gate terminal has no lockout.** Its username is public, so a lockout would let anybody close the gate; failed attempts are limited per address instead. A new password ends its open sessions.
- **A participation record from before events had ids is filed under an event at start-up.** If that would give a person two records for one event, start-up stops.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [checkout, resale and reconciliation](features/checkout.md), [ticket delivery](features/ticket-delivery.md), [participation](features/event-participation.md), [historical sales reports](features/ticket-vendor-integration.md), [donor list](features/accountant-donor-list.md), [attendance forecast](features/attendance-forecast.md)
- [Glossary](../../../../CONTEXT.md)
