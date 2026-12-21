<!-- freshness:triggers
  src/Sections/Humans.Scanner/**
  src/Humans.Base/Authorization/PolicyNames.cs
  src/Humans.Web/Authorization/AuthorizationPolicyExtensions.cs
  src/Sections/Humans.Tickets/Section.cs
  src/Humans.Web/Program.cs
  src/Humans.Base/Issues/IIssueQueueOwner.cs
  src/Sections/Humans.Settings/Contracts/ISettingsService.cs
  src/Sections/Humans.Settings/Contracts/EventSettingsInfo.cs
  tests/Humans.Web.Tests/Authorization/EndpointAuthorizationTests.cs
-->
<!-- freshness:flag-on-change
  Client-only barcode decode, read-only ticket lookup via ITicketService, door context (EE/check-in/consents/provide), and the never-a-check-in-tool negative rules — review when ScannerController, the scanner views, or the scanner JS change.
-->

# Scanner

## Purpose

Scanner gives ticket staff two tools that use the camera of a phone or laptop. One reads any barcode. The other looks up a ticket and shows who it belongs to and what matters at the door.

**What good looks like.** Someone at the gate has a question about a ticket, and the answer is on the screen seconds after scanning. A code the camera cannot read can be typed.

**Deliberate choices.** Scanner only reads. Looking up a ticket never lets anyone in, so staff can look as often as they like without changing anything. The barcode reader works entirely in the browser and sends nothing to Humans.

**Out of scope.** Letting people in and recording arrivals (Gate), and selling and changing tickets (Tickets).

What staff do here is in the [feature spec](features/scanner-barcode.md).

## Invariants

- **Scanner-1.** Neither tool ever checks anyone in, or changes a ticket or anything else in Humans.
- **Scanner-2.** What the barcode tool reads never leaves the browser.
- **Scanner-3.** The ticket lookup finds only tickets of the current event.
- **Scanner-4.** Early entry, check-in time, unsigned documents, shifts and offered events are shown only when the ticket is linked to a human.
- **Scanner-5.** Starting a new lookup clears the previous person's card, and an earlier lookup that finishes late never replaces a newer one.
- **Scanner-6.** The camera is switched off when the user presses Stop or leaves the page.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Tickets Admin, Board, Admin | Use both tools. The ticket card shows the holder's name and email address, and for a linked human the details in Scanner-4 |

## Negative Access Rules

- Any other member **cannot** open Scanner.
- The shared gate laptop **cannot** open Scanner, although its account passes the policy: it is always sent back to `/Gate`.

## Concepts

- **Barcode tool** (`/Scanner/Barcode`): shows the text in a code. Web addresses become links; the list disappears on refresh.
- **Ticket lookup** (`/Scanner/Tickets`): finds a ticket by its code, scanned or typed.
- **Ticket card**: the result of a lookup.
- **Provides**: the shifts the person committed to and the events they offer.

## Triggers

None.

## Architecture

**Owning services:** None: `ScannerController` reads from other sections.
**Owned tables:** None.
**Caching:** none.

Scanner has no public interface.

What the code does on purpose, and a change could easily break:

- **Favourited events are left out of the ticket card.** They are what the person wants to visit, not what they provide.
- **The lookup refuses redirects**, or a sign-in page could be shown as a ticket card.
- **The barcode reader uses the browser's own decoder**, and our own copy of ZXing where the browser has none.
- **Scanner refers to the whole Tickets project, and its views import Tickets' tag helpers.** Without them the ticket stub shows as plain text, and nothing fails.
- **`Section.Register` is empty, but the class must stay**: it is what makes the pages exist.

## Reference

- [Barcode tool](features/scanner-barcode.md): what staff do here
- [Gate terminal login](features/gate-terminal-login.md): the shared laptop at the gate
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): what the ticket card reads from other sections
