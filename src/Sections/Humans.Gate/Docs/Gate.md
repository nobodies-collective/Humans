<!-- freshness:triggers
  src/Sections/Humans.Gate/**
  src/Sections/Humans.Tickets.Contracts/**
  src/Sections/Humans.EarlyEntry/**
  src/Sections/Humans.Settings/Contracts/**
  src/Humans.Base/Users/IUserService.cs
  src/Humans.Base/Users/PersonSearchFields.cs
  tests/Humans.Integration.Tests/Controllers/GatePageRenderTests.cs
-->
<!-- freshness:flag-on-change
  The job list, admission verdict precedence, server-authoritative dedupe, the attendance-gateway
  posture, and the GDPR/merge/retention wiring — review when Gate services, entities, controller,
  or jobs change.
-->

# Gate

## Purpose

One fast, fail-safe admission decision per ticket at the door. The server clock decides, and the result is one append-only record (an undo only stamps it): Humans is the system of record for gate admission.

The gate has exactly these jobs. Anything not on this list does not belong in the section; a new job needs Peter's yes before it is added here or built.

1. **Scan a ticket** and show a green (admit), red (stop) or amber (get a supervisor) card.
2. **Check the photo ID**: the agent taps Yes or No against the name on the ticket.
3. **Supervisor override** with the one shared PIN, for a guest who is too early or a kid without ID.
4. **Find a ticket by name** when the guest has no QR code.
5. **Undo** an entry made by mistake.
6. **Arrivals report**: who came in, per day.
7. **One setting**: when general entry opens.

Behind those, scans are purged after the retention window, and Gate takes part in GDPR export, erasure and account merges.

**What good looks like.** An agent scans, sees a red, amber or green card, confirms the photo ID with Yes or No, and moves on. Nobody is silently admitted when settings are missing. Every admit and override can be traced afterwards.

**Deliberate choices.** Scans are purged after the retention window. The terminal scans as one shared gate account, so scans name no individual staffer.

**Out of scope.** Any signing or consent step at the gate, an alert for no-show build shifts, personal staff logins or PINs, a staff leaderboard, and writing check-ins to the ticket vendor.

## Invariants

"Ticket admin" means a human with the Tickets Admin or Admin role.

### Who may do what

- **Gate-1.** Only the gate terminal account, a ticket admin or Board can scan or look up a ticket.
- **Gate-22.** Only the gate terminal account or a ticket admin can admit a guest or undo an entry at the door.
- **Gate-2.** The gate terminal account can reach only the gate pages and its own sign-in and sign-out.
- **Gate-3.** Only a ticket admin or Board can open the arrivals report.
- **Gate-23.** Only a ticket admin can undo an entry from the arrivals report or set when general entry opens.

### Deciding entry

- **Gate-4.** When the agent confirms, the server checks the ticket again using its own clock.
- **Gate-5.** The gate admits only a valid ticket issued by Humans.
- **Gate-6.** While no general entry time is set, nobody can be admitted, not even with the PIN.
- **Gate-24.** While no general entry time is set, every otherwise valid ticket shows amber.
- **Gate-7.** Before general entry, a guest comes in only if their early entry has started or a supervisor overrides.
- **Gate-8.** When Humans cannot tell whether a guest has early entry, because their ticket matches no account, the card is amber, not red.
- **Gate-9.** Nobody is admitted without a photo ID that matches the ticket name, except a child whom a supervisor passes with the PIN.
- **Gate-21.** Answering No to the ID question records a refusal.
- **Gate-10.** A ticket that already came in is refused, even with an override.
- **Gate-25.** A guest who goes out and comes back in uses the wristband, not a second scan.
- **Gate-11.** A ticket in resale cannot be used until it is taken off the market.
- **Gate-12.** A child or companion ticket without its own account uses the early entry of the adult it belongs to.

### Supervisor PIN

- **Gate-13.** The shared PIN can override only three things: a guest who is too early, a guest whose early entry is unknown, and a child without ID.
- **Gate-26.** While no PIN is configured, every override is refused.
- **Gate-14.** Five wrong PINs lock overrides and the undo at the door for 15 minutes, on every tablet and even for the right PIN.
- **Gate-27.** Tickets can still be scanned while overrides are locked because of wrong PINs.

### Finding and undoing

- **Gate-15.** Searching by name at the gate shows only the ticket's own name and type.
- **Gate-28.** Picking a ticket from a name search runs the normal scan of that ticket.
- **Gate-16.** A verdict card never shows why a guest has early entry or who scanned the ticket before.
- **Gate-17.** Undoing an entry at the door needs the PIN.
- **Gate-29.** Undoing an entry in the arrivals report needs a written reason.
- **Gate-30.** Undoing an entry makes the ticket scannable again.
- **Gate-31.** Undoing an entry keeps the original entry on record.

### Records

- **Gate-19.** An admitted guest whose ticket matches an account is marked as attended for the active event.
- **Gate-32.** A guest still comes in when marking them as attended fails.
- **Gate-20.** Erasing a guest removes them from the scans made of their ticket.
- **Gate-33.** The account that made or undid a scan stays on the scan until it is purged, even after erasure, because scans are the venue's access record.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Gate terminal account | The shared account on the gate tablet: scan, find by name, admit, override and undo with the PIN |
| Tickets Admin, Admin | The same, plus the arrivals report, undo with a reason, and the general entry time |
| Board | Scan and find tickets, and read the arrivals report |
| Supervisor | Not a role: whoever knows the shared PIN |

## Negative Access Rules

- Members and coordinators **cannot** open any gate page.
- Board **cannot** admit anyone or undo an entry.
- Board **cannot** change when general entry opens.
- The gate terminal account **cannot** open the arrivals report, or anything else in Humans.
- Gate staff **cannot** find a guest by email.
- Gate staff **cannot** see the name a search matched on, when it is not the name on the ticket.

## Concepts

- **Scan**: one recorded decision about one ticket.
- **General entry**: the moment from which any valid ticket may come in.
- **Early entry**: permission to arrive before that, worked out by [Early Entry](../../Humans.EarlyEntry/Docs/EarlyEntry.md).
- **Green, red, amber**: admit, stop, get a supervisor.
- **Override**: a supervisor's PIN letting in someone the card did not.
- **Scanner** is a separate section with read-only ticket tools; it must never check anyone in.

## Triggers

- **Admitting a guest** marks them as attended.
- **Undoing an entry** puts the guest back to ticketed, unless another entry of theirs for the same event still stands.
- **Undoing an entry** writes an audit entry.
- **An admitted ticket** can no longer be offered or sold on resale.
- **The kiosk clears itself** so names do not stay on screen: after 10 seconds for an admit, 30 for a stop or amber, and 60 for an open ID check or name search.
- **Every day** scans older than the retention period in Settings are deleted.
- **A data export** lists each scan the member is part of, with time, verdict, lane, when it was undone, and whether they were the guest, the scanner or the one who undid it.
- **A data export** leaves out the ticket codes and the other people on the member's gate scans.
- **Merging accounts** moves scans to the surviving account.

## Architecture

**Owning services:** `GateService` (scan, decide, undo, report, setting), `GateAdmissionReads` (which tickets came in, for Tickets)
**Owned tables:** `gate_scan_events`, `gate_settings`
**Caching:** none, on purpose: a stale answer admits or blocks the wrong person.

| Public interface | For |
|---|---|
| `IGateAdmissions` | Tickets, so a used ticket is never resold |

What the code does on purpose, and a change could easily break:

- **A unique database index stops double entry**, not the check before it. Two lanes can scan the same ticket at the same moment. An undo empties the indexed field so the ticket can be scanned again.
- **Order of checks matters:** unknown or void, already in, no entry time set, general entry open, unmatched ticket, early entry, too early.
- **The arrivals report counts a scan only if its ticket belongs to the active event**, by day in the event's timezone.
- **The kiosk refuses redirects when asking for a card.** After a sign-out the answer would be the login page, which must never pass for a verdict.
- **The kiosk is English only**, and typing "logout" is the only way off it.
- **`GateAdmissionReads` is separate from `GateService`** because Tickets and Gate each need the other.
- **Two retired audit actions about staff PINs stay declared**, so old audit entries can still be read.

## Reference

- Pages: `/Gate` (the kiosk), `/Gate/Report` (arrivals) and `/Settings#gate` (general entry)
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Gate terminal sign-in](../../Humans.Scanner/Docs/features/gate-terminal-login.md): how the shared laptop is set up
