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

"The ticketing team" means a human with the Tickets Admin or Admin role.

### Price and buying

- **Tickets-1.** A buyer's own ticket costs the price wave of the day, or their cheapest class price instead, minus all their discounts, and never less than zero.
- **Tickets-2.** A price the buyer was granted early stays theirs: a wave pin gives them the wave of the day they got the grant when that is cheaper.
- **Tickets-3.** A ticket for another adult always costs the public price.
- **Tickets-4.** The payment platform charges exactly the lines Humans sends, and Humans refuses to sell when it cannot.
- **Tickets-5.** In early sales only people with an early access grant can buy, only for themselves and their children, and only one early access discount applies, the largest.
- **Tickets-6.** A person holds at most one adult or companion ticket per event; a ticket in resale or on an unpaid order counts. A late payment can still give them a second, which the ticketing team is told about.
- **Tickets-7.** A buyer can add up to 10 other people, who must already be in Humans with that verified email and a legal name; no account is made for them.
- **Tickets-8.** A buyer can add up to 6 children, only beside their own ticket; Humans records the child's name and ticket type, and no birth date.
- **Tickets-9.** No order starts that would put the event over capacity. A payment that arrives late still gets its tickets, even one over, and is flagged for the ticketing team.
- **Tickets-10.** When an event has ticket rules, nobody buys without accepting the exact version in force; when they cannot be read, nothing is sold.
- **Tickets-11.** The part of a VIP ticket above the ticket price is a donation, without VAT.
- **Tickets-12.** A paid order stays paid, and each of its tickets is issued once.
- **Tickets-13.** An unpaid order holds its tickets for an hour; one whose payment is on its way holds them until it succeeds or fails, and nobody can cancel it.

### Refunds and chargebacks

- **Tickets-14.** Only the ticketing team refunds an order from its page, only a paid one, always with a reason.
- **Tickets-15.** Refunds never add up to more than an order's tickets cost, less what the buyer's bank has taken back; donations are not refunded.
- **Tickets-16.** Asking for a refund twice never sends the money twice, and a refund whose outcome is unknown counts as sent until it is known.
- **Tickets-17.** A refund alone never voids a ticket. Voiding asks what to refund, and when that refund is declined nothing is voided.
- **Tickets-18.** A chargeback never voids a ticket by itself. The ticketing team is told, and the order's tickets cannot be offered for resale while it stands.
- **Tickets-19.** Cancelling an event voids every ticket, refunds the tickets of every paid order, emails the buyers and closes sales for good; donations are not refunded.

### Resale

- **Tickets-20.** Only the holder can offer an adult ticket for resale. Refuse the offer if the gate already admitted that ticket or an attached ticket.
- **Tickets-21.** Tickets in the queue sell oldest first, unless an invited buyer takes theirs before, at the current public price less the buyer's discounts.
- **Tickets-22.** A sold ticket stops working and the buyer gets a new one. Its child and companion tickets are voided and refunded with it.
- **Tickets-23.** Wait at least 12 hours after a resale before refunding the original payment. The money goes back the way it was paid, even if the seller did not pay it. If the buyer's payment no longer stands, the ticketing team decides.
- **Tickets-24.** A ticket that did not sell goes back to its holder without a refund, and still admits them.
- **Tickets-25.** A holder can invite at most ten people per ticket; an invitation works only for the invited address, and only for the buyer's own ticket.

### Tickets and the gate

- **Tickets-26.** The gate admits only valid tickets issued by Humans.
- **Tickets-43.** A ticket in resale cannot be used until it is taken off the market.
- **Tickets-27.** A holder never renames a ticket. The ticketing team can correct the holder's legal name, or move a full price ticket with nothing attached to it to another person who holds none.
- **Tickets-28.** A companion ticket is free, one per adult ticket, within capacity, approved by the ticketing team, never resold alone, and voided with the adult's.
- **Tickets-29.** Only an Admin override restores a voided ticket, moves a reduced price ticket, or issues a companion ticket past capacity; each needs a reason and is audited.
- **Tickets-30.** Every change to an order or its tickets is on the order's timeline, except erasure and account merges; the timeline only grows and holds no names or emails.

### Access and personal data

- **Tickets-31.** A buyer sees the whole order. Another holder sees only their own lines, without the totals or the payment link; everybody else is told it does not exist.
- **Tickets-32.** A person's tickets, QR codes included, are shown to them and to the people who administer members or tickets, never on their public profile.
- **Tickets-33.** The person named on a ticket is its holder. Buying it for someone else does not make the buyer its holder.
- **Tickets-34.** An old Ticket Tailor order or ticket is linked to a person only by an address that exactly one person has verified.
- **Tickets-46.** A person cannot remove an address that links them to an old Ticket Tailor order or ticket.
- **Tickets-35.** If the member holds a ticket, wait until the post-event hold ends before erasing the account.
- **Tickets-36.** Erasing a member removes their data at the payment platform first, and stops if that fails. It then voids their tickets, withdraws their offers and removes names and emails, their children's included; amounts, dates and participation stay.
- **Tickets-37.** After the post-event hold, the platform is asked to erase what it still keeps about the event's buyers.
- **Tickets-38.** Buyer, attendee and donor downloads follow the [shared bulk export rule](../../../../docs/architecture/design-rules.md#personal-data).

### Participation and reports

- **Tickets-39.** Holding a ticket marks a person as ticketed for the event, even after they said they were not coming; losing the last one clears only that mark.
- **Tickets-40.** An arrival keeps its first time, and only the gate's own undo removes it.
- **Tickets-41.** Only paid orders count in the sales totals. Refunded orders appear in the accountant's report with what went back and the fees we still paid.
- **Tickets-42.** Money taken on a payment platform is compared with Humans' orders every day, and a difference is mailed to the ticketing team until it is settled.
- **Tickets-44.** The attendance forecast gains one day a night while an event sells, and a past day never changes, whatever model comes later.
- **Tickets-45.** Anyone with its link sees the forecast's expected range, rounded to hundreds. Tickets sold are never public: only people who may read ticket administration see them beside it.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Signed-out visitor | See what is on sale at the public price, ask for a sign-in link, and see an attendance forecast they have the link to |
| Any active member | Buy tickets, see and cancel their own unpaid order, see their tickets and QR codes, offer a ticket for resale and invite buyers, ask for a companion ticket, say they are not attending and take that back |
| Somebody who is suspended, rejected or waiting for deletion | See their own tickets and QR codes |
| Board | Read orders, attendees, refunds, resale, reports, settings, reconciliation, the gate terminal's status and who is onsite |
| Tickets Admin | All Board capabilities. Additionally: ticketing settings, setting the attendance forecast by hand, opening and pausing resale, refunds, voids, renames, companion tickets, resending emails, the post-event hold, attendee, order and accountant downloads, contact import, the gate terminal password, and issues filed on Tickets |
| Admin | All Tickets Admin capabilities. Additionally: overrides, cancelling an event, the donor list, and the participation import |
| Gate terminal account | The Gate pages only; it has no role |

## Negative Access Rules

- Members **cannot** open the ticket administration pages.
- Board **cannot** change settings, set the forecast by hand, refund, void, rename, issue, resend, import contacts, set the gate password, or download buyers and attendees.
- Tickets Admin **cannot** use an override, cancel an event, download the donor list, or import participation.
- A member **cannot** act on another holder's ticket, or say for somebody else that they are not attending.
- Members and visitors **cannot** see how many tickets are sold.
- A holder **cannot** withdraw an offer while a buyer's unpaid order holds it.
- An Admin **cannot** refund a donation, or change the settings, reopen resale or restore a ticket after an event is cancelled.
- An Admin **cannot** see or change a payment platform's keys in Humans; they are only shown as set or missing.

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

- **A paid order** emails each holder their ticket and the buyer a receipt, and two days later invites each holder to volunteer, unless they turned such mail off.
- **A failed or lapsed payment, a sold or unsold resale, a corrected ticket and a cancelled event** each email the person concerned.
- **A chargeback that opens or grows** emails the ticketing team, again every night while the order still has a working ticket.
- **Every five minutes** open orders are checked with their platform; **every evening** resale refunds go out; **every night** money is reconciled and platform data past the post-event hold is erased.
- **Settings, forecasts set by hand, refunds, voids, renames, overrides, resale changes, companion decisions, resends, downloads, imports and the gate password** each write an audit entry.
- **A gate admission** marks the holder as attended and shows "Onsite since" to them and to people who may read tickets.
- **A data export** holds the member's orders, tickets, offers, companion requests, old transfers and participation. It never tells one holder who paid, or one side of a transfer who the other was.
- **An account merge** moves everything to the surviving account; when both have participation for an event, attended wins over ticketed, and that over not coming.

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
