<!-- freshness:triggers
  src/Sections/Humans.TicketTailor/**
  src/Sections/Humans.Tickets/Contracts/ITicketVendorService.cs
  src/Sections/Humans.Tickets/Contracts/TicketVendorSettings.cs
  src/Sections/Humans.Tickets/Services/Stores/CachingTicketVendorService.cs
  src/Sections/Humans.Tickets/Section.cs
  tests/Humans.Web.Tests/Architecture/TicketVendorPortArchitectureTests.cs
  tests/Humans.TicketTailor.Tests/**
  src/Sections/Humans.Tickets.Contracts/TicketVendorServiceKeys.cs
  src/Sections/Humans.Tickets/Services/TicketVendorGateway.cs
  src/Sections/Humans.Tickets/Health/TicketVendorHealthCheck.cs
  src/Humans.Base/Extensions/LoggerTimingExtensions.cs
  src/Humans.Base/Http/ApiClientBase.cs
-->
<!-- freshness:flag-on-change
  The environment switch, the calls to Ticket Tailor and how they fail.
-->

# TicketTailor

## Purpose

TicketTailor is the connection to Ticket Tailor, the outside ticket shop the association used before Humans sold tickets itself. Humans still needs it for two things: making the discount codes that Campaigns hands out, and checking that Ticket Tailor answers.

**What good looks like.** A campaign gets exactly the codes it asked for, with the right discount and end date. When Ticket Tailor is slow or down, Humans says so instead of handing out codes that do not exist.

**Deliberate choices.** Only production talks to the real Ticket Tailor; every other environment uses a stand-in that invents its answers, because a test must never write to the live shop. A failed request for codes is never repeated by itself, since the first attempt may already have made them. The connection lives in its own section, so it can be replaced or removed without touching Tickets.

**Out of scope.** The old orders and attendees, and the reports about them (Tickets). Who gets a code (Campaigns). Selling tickets (Tickets, through Box Office, pretix or Hi.Events).

## Invariants

- **TicketTailor-1.** Only production reaches the live Ticket Tailor account, whatever key is configured elsewhere.
- **TicketTailor-2.** A discount code counts as created only when Ticket Tailor returns it.
- **TicketTailor-4.** A missing or unreadable answer from Ticket Tailor is an error.
- **TicketTailor-3.** Humans never automatically repeats a failed request for discount codes, because the first request may already have made them.

## Actors & Roles

No human uses this section directly: it has no pages. Tickets asks it for codes and for the health check.

## Negative Access Rules

- Sections other than Tickets **cannot** use the connection to Ticket Tailor; they ask Tickets.
- A test, preview or development environment **cannot** reach the live shop.

## Concepts

- **Discount code**: a code starting with `NOBO-`, for a percentage or a fixed amount off, with an optional end date.
- **Stand-in**: the version used outside production, with a made-up event and codes.

## Triggers

None.

## Architecture

**Owning services:** `TicketTailorService` (live), `StubTicketVendorService` (stand-in)
**Owned tables:** none; the old orders are Tickets'
**Caching:** none here; Tickets caches the health answer, so that survives a change of vendor

It has no public interface. It implements Tickets' `ITicketVendorService`. Its settings are Tickets' `TicketVendor` section and `TICKET_VENDOR_API_KEY`, so removing this section does not take them along.

What the code does on purpose, and a change could easily break:

- **The environment name decides, never the key.** Anything but exactly `Production` gets the stand-in.
- **Calls may take 90 seconds.** Ticket Tailor regularly needs 20 to 30 in production.
- **Every failure is an `HttpRequestException`** with the vendor's status when there was one; Tickets decides on that.
- **A fixed discount is sent in cents, a percentage as it is.**
- **Capacity is added up per ticket group.** Ticket types share one pool, so adding those up counts too many.

## Reference

- [Data access](data-access.md): which other sections it uses
- [Tickets](../../Humans.Tickets/Docs/Tickets.md)
- [Ticket Tailor's discount API](https://developers.tickettailor.com/docs/api/create-discount-code/)
