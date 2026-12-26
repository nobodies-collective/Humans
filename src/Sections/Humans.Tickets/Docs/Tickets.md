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

- **Tickets-1.** A buyer pays for their own ticket the price of the current wave, or their cheapest class price if they have one, minus all their discounts, and never less than zero.
- **Tickets-2.** Somebody with a wave pin grant pays the price of the wave on the day they got the grant, when that is cheaper than today's wave.
- **Tickets-3.** A ticket for another adult always costs the public price.
- **Tickets-4.** The payment platform charges exactly the lines Humans sends.
- **Tickets-47.** Humans refuses to sell when the payment platform cannot charge exactly the lines Humans sends.
- **Tickets-5.** In early sales, only people with an early access grant can buy.
- **Tickets-48.** In early sales, people can buy only for themselves and their children.
- **Tickets-49.** Somebody with several early access discounts gets only the largest one.
- **Tickets-6.** A person holds at most one adult or companion ticket per event, counting tickets in resale or on an unpaid order, unless a late payment gives them a second.
- **Tickets-50.** The ticketing team is told when a late payment gives a person a second ticket.
- **Tickets-7.** A buyer can add at most 10 other people to an order.
- **Tickets-51.** A buyer can add another person only if that person is already in Humans, with a legal name and with the email address the buyer entered verified.
- **Tickets-52.** Adding another person to an order never makes an account for them.
- **Tickets-8.** A buyer can add at most 6 children to an order.
- **Tickets-53.** Children can be added only to an order that also has the buyer's own ticket.
- **Tickets-54.** For a child on an order, Humans records only the name and the ticket type, never a birth date.
- **Tickets-9.** No order starts that would put the event over capacity.
- **Tickets-55.** A payment that arrives late still gets its tickets, even when that puts the event over capacity.
- **Tickets-56.** Every order that was paid late is flagged for the ticketing team.
- **Tickets-10.** When an event has ticket rules, nobody can buy without accepting the exact version in force.
- **Tickets-57.** Nothing is sold for an event while its ticket rules cannot be read.
- **Tickets-11.** The part of a VIP ticket above the ticket price is a donation, without VAT.
- **Tickets-12.** A paid order stays paid.
- **Tickets-58.** Each ticket of a paid order is issued exactly once.
- **Tickets-13.** An unpaid order holds its tickets for an hour.
- **Tickets-59.** An order whose payment is on its way holds its tickets until the payment succeeds or fails.
- **Tickets-60.** Nobody can cancel an order whose payment is on its way.

### Refunds and chargebacks

- **Tickets-14.** Only the ticketing team refunds an order from its page, only a paid one, always with a reason.
- **Tickets-15.** The refunds of an order never add up to more than its tickets cost, less what the buyer's bank has taken back.
- **Tickets-61.** Donations are not refunded.
- **Tickets-16.** Asking for the same refund twice never sends the money twice.
- **Tickets-62.** A refund whose outcome is unknown counts as sent until the outcome is known.
- **Tickets-17.** A refund alone never voids a ticket.
- **Tickets-63.** Voiding a ticket always asks how much to refund.
- **Tickets-64.** A ticket is not voided when the refund that goes with the voiding is declined.
- **Tickets-18.** A chargeback never voids a ticket by itself.
- **Tickets-65.** The tickets of an order cannot be offered for resale while the buyer's bank has taken money back for that order.
- **Tickets-19.** Cancelling an event voids every ticket for it.
- **Tickets-66.** Cancelling an event refunds the tickets of every paid order.
- **Tickets-67.** Cancelling an event sends every buyer an email.
- **Tickets-68.** Cancelling an event closes its sales for good.

### Resale

- **Tickets-20.** Only the holder can offer an adult ticket for resale.
- **Tickets-69.** A ticket cannot be offered for resale once the gate has admitted that ticket, or a child or companion ticket that belongs to it.
- **Tickets-21.** The resale queue sells the oldest offer first, unless an invited buyer has already bought the ticket that they were invited to.
- **Tickets-70.** A ticket in resale costs the current public price, less the buyer's discounts.
- **Tickets-22.** When a ticket is resold, the buyer gets a new ticket in place of the old one, which stops working.
- **Tickets-71.** When an adult ticket is resold, its child and companion tickets are voided and refunded with it.
- **Tickets-23.** After a resale, the original payment is refunded only when at least 12 hours have passed.
- **Tickets-72.** The refund after a resale goes back the way the ticket was first paid, even if the seller was not the one who paid.
- **Tickets-73.** The ticketing team decides about the refund after a resale when the new buyer's payment has failed, or was refunded or taken back by their bank.
- **Tickets-24.** A ticket in resale that is still unsold when sales close admits its holder again, without a refund.
- **Tickets-25.** A holder can invite at most ten people to buy one ticket in resale.
- **Tickets-74.** A resale invitation works only for the invited address, and only to buy that person's own ticket.

### Tickets and the gate

- **Tickets-27.** A holder can never rename a ticket.
- **Tickets-75.** The ticketing team can correct the legal name of a ticket's holder.
- **Tickets-76.** The ticketing team can move a full price ticket to another person only if no child or companion ticket belongs to it and that person holds no ticket.
- **Tickets-28.** An adult ticket can have at most one companion ticket, which is free.
- **Tickets-77.** A companion ticket is issued only if the ticketing team approves it and there is capacity left, unless an Admin overrides the capacity (Tickets-29).
- **Tickets-78.** A companion ticket is never resold without its adult ticket.
- **Tickets-79.** When an adult ticket is voided, its companion ticket is voided too.
- **Tickets-29.** Only an Admin override can restore a voided ticket, move a reduced price ticket, or issue a companion ticket past capacity.
- **Tickets-80.** Every Admin override on a ticket needs a reason.
- **Tickets-30.** Every change to an order or its tickets is on the order's timeline, except erasure and account merges.
- **Tickets-81.** Entries on an order's timeline are never changed or removed.
- **Tickets-82.** An order's timeline holds no names or emails.

### Access and personal data

- **Tickets-31.** A buyer sees the whole order.
- **Tickets-83.** A holder who is not the buyer sees only their own lines of the order, without the totals or the payment link.
- **Tickets-84.** Anybody who is not the buyer, not a holder on the order and may not read ticket administration is told that the order does not exist.
- **Tickets-32.** A person's tickets, QR codes included, are shown to them and to the people who administer members or tickets, never on their public profile.
- **Tickets-33.** The person named on a ticket is its holder, even when somebody else bought the ticket.
- **Tickets-34.** An old Ticket Tailor order or ticket is linked to a person only by an address that exactly one person has verified.
- **Tickets-46.** A person cannot remove an address that links them to an old Ticket Tailor order.
- **Tickets-35.** The account of a member who holds a ticket is erased only after the post-event hold ends.
- **Tickets-36.** Erasing a member first removes their data at the payment platform, and stops if that fails.
- **Tickets-85.** Erasing a member voids their tickets and withdraws their resale offers.
- **Tickets-86.** Erasing a member removes their names and emails from Tickets, and those of their children.
- **Tickets-87.** Amounts, dates and participation stay when a member is erased.
- **Tickets-37.** After the post-event hold, the platform is asked to erase what it still keeps about the event's buyers.

### Participation and reports

- **Tickets-39.** Holding a ticket marks a person as ticketed for the event, even after they said they were not coming.
- **Tickets-88.** Losing the last ticket for an event clears only the mark that the person has a ticket, not what they said about coming.
- **Tickets-40.** An arrival keeps its first time, and only the gate's own undo removes it.
- **Tickets-41.** Only paid orders count in the sales totals.
- **Tickets-89.** Refunded orders appear in the accountant's report, with what went back and the fees we still paid.
- **Tickets-42.** Money taken on a payment platform is compared with Humans' orders every day, and a difference is mailed to the ticketing team until it is settled.
- **Tickets-44.** While an event is on sale, one day is added to its attendance forecast every night.
- **Tickets-90.** A past day in the attendance forecast never changes, even when a new forecast model is used.
- **Tickets-45.** Anyone with the link to an attendance forecast sees the expected range, rounded to hundreds.
- **Tickets-91.** Beside the attendance forecast, only people who may read ticket administration see the number of tickets sold.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Signed-out visitor | See what is on sale at the public price, ask for a sign-in link, and see an attendance forecast they have the link to |
| Any signed-in human | Buy tickets, see and cancel their own unpaid order, see their tickets and QR codes, offer a ticket for resale and invite buyers, ask for a companion ticket, say they are not attending and take that back |
| Board | Read orders, attendees, refunds, resale, reports, settings, reconciliation, the gate terminal's status and who is onsite |
| Tickets Admin | All Board capabilities. Additionally: ticketing settings, setting the attendance forecast by hand, opening and pausing resale, refunds, voids, renames, companion tickets, resending emails, the post-event hold, attendee, order and accountant downloads, contact import, the gate terminal password, and issues filed on Tickets |
| Admin | All Tickets Admin capabilities. Additionally: overrides, cancelling an event, the donor list, and the participation import |
| Gate terminal account | The Gate pages only; it has no role |

## Negative Access Rules

- Members **cannot** open the ticket administration pages.
- Board **cannot** change settings, set the forecast by hand, refund, void, rename, issue, resend, import contacts, set the gate password, or download buyers and attendees.
- Tickets Admin **cannot** use an override, cancel an event, download the donor list, or import participation.
- A member **cannot** act on another holder's ticket.
- A member **cannot** say for somebody else that this person is not attending.
- Members and visitors **cannot** see how many tickets are sold.
- A holder **cannot** withdraw an offer while a buyer's unpaid order holds it.
- An Admin **cannot** refund a donation.
- After an event is cancelled, an Admin **cannot** change its ticketing settings, reopen its resale or restore a ticket for it.
- An Admin **cannot** see a payment platform's keys in Humans, only whether each is set or missing.
- An Admin **cannot** change a payment platform's keys in Humans.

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

- **A paid order** emails each holder their ticket and the buyer a receipt.
- **Two days after an order is paid**, each holder is invited to volunteer, unless they turned such mail off.
- **A failed or lapsed payment, a sold or unsold resale, a corrected ticket and a cancelled event** each email the person concerned.
- **A chargeback that opens or grows** emails the ticketing team, again every night while the order still has a working ticket.
- **Every five minutes**, open orders are checked with their payment platform.
- **Every evening**, the refunds for resold tickets go out.
- **Every night**, personal data at the payment platforms that is past the post-event hold is erased.
- **Settings, forecasts set by hand, refunds, voids, renames, overrides, resale changes, companion decisions, resends, downloads, imports and the gate password** each write an audit entry.
- **A gate admission** marks the holder as attended.
- **A gate admission** shows "Onsite since" to the holder and to people who may read tickets.
- **A data export** holds the member's orders, tickets, resale offers, companion requests, old transfers and participation.
- **A data export** never tells one holder who paid, or one side of an old ticket transfer who the other side was.
- **An account merge** moves everything Tickets keeps about a person to the surviving account.
- **An account merge** where both accounts have participation for one event keeps attended over ticketed, and ticketed over not coming.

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
