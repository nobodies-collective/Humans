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

**Deliberate choices.** Humans never writes check-ins back to Ticket Tailor; scans are purged after the retention window. The terminal scans as one shared gate account, so scans name no individual staffer.

**Out of scope.** Any signing or consent step at the gate, an alert for no-show build shifts, personal staff logins or PINs, a staff leaderboard, and writing check-ins to the ticket vendor.

## Invariants

"Ticket admin" means a human with the Tickets Admin or Admin role.

### Who may do what

- **Gate-1.** Only the gate terminal account, a ticket admin or Board can scan or look up a ticket; only the gate terminal account or a ticket admin can admit a guest or undo an entry at the door.
- **Gate-2.** The gate terminal account can reach only the gate pages and its own sign-in and sign-out.
- **Gate-3.** Only a ticket admin or Board can open the arrivals report; only a ticket admin can undo an entry from it or set when general entry opens.

### Deciding entry

- **Gate-4.** Humans checks the ticket again when the agent confirms, using the server's clock; what the tablet showed never admits anyone.
- **Gate-5.** A ticket that is unknown, void, withdrawn or resold, or that already came in here or in Ticket Tailor's own scanner, is stopped, and no override can let it in.
- **Gate-6.** While no general entry time is set, every otherwise valid ticket shows amber and nobody can be admitted, not even with the PIN.
- **Gate-7.** Before general entry, a guest comes in only if their early entry has started or a supervisor overrides.
- **Gate-8.** When Humans cannot tell whether a guest has early entry, because their ticket matches no account, the card is amber, not red.
- **Gate-9.** Nobody is admitted without a photo ID that matches the ticket name, except a child or an early guest whom a supervisor passes with the PIN. Answering No records a refusal.
- **Gate-10.** A ticket admits once. Going out and back in is handled by the wristband, not a second scan.
- **Gate-11.** A ticket waiting in the resale queue is stopped until its holder withdraws it, or until sales close; a child or companion ticket is stopped while its adult's ticket waits.
- **Gate-12.** A child or companion ticket without its own account uses the early entry of the adult it belongs to.

### Supervisor PIN

- **Gate-13.** The shared PIN overrides only three things: too early, early entry unknown, and a child without ID. With no PIN configured, every override is refused.
- **Gate-14.** Five wrong PINs lock overrides and the undo at the door for 15 minutes, on every tablet and even for the right PIN. Scanning goes on.

### Finding and undoing

- **Gate-15.** Searching by name shows only the ticket's own name and type. Email never matches, and picking a result runs the normal scan.
- **Gate-16.** A verdict card never shows why a guest has early entry or who scanned the ticket before.
- **Gate-17.** Undoing an entry needs the PIN at the door or a written reason on the report, makes the ticket scannable again, and keeps the original record.
- **Gate-18.** An entry cannot be undone when Ticket Tailor itself shows the ticket as checked in.

### Records

- **Gate-19.** An admitted guest whose ticket matches an account is marked as attended for the active event; if that fails, the guest still comes in.
- **Gate-20.** Erasing a guest removes them from the scans made of their ticket. The account that made or undid a scan stays on it until the scan is purged, as the venue's access record.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Gate terminal account | The shared account on the gate tablet: scan, find by name, admit, override and undo with the PIN |
| Tickets Admin, Admin | The same, plus the arrivals report, undo with a reason, and the general entry time |
| Board | Scan and find tickets, and read the arrivals report |
| Supervisor | Not a role: whoever knows the shared PIN |

## Negative Access Rules

- Members and coordinators **cannot** open any gate page.
- Board **cannot** admit anyone, undo an entry or change the entry time.
- The gate terminal account **cannot** open the arrivals report, or anything else in Humans.
- Gate staff **cannot** find a guest by email, or see the name a search matched on.

## Concepts

- **Scan**: one recorded decision about one ticket.
- **General entry**: the moment from which any valid ticket may come in.
- **Early entry**: permission to arrive before that, worked out by [Early Entry](../../Humans.EarlyEntry/Docs/EarlyEntry.md).
- **Green, red, amber**: admit, stop, get a supervisor.
- **Override**: a supervisor's PIN letting in someone the card did not.
- **Scanner** is a separate section with read-only ticket tools; it must never check anyone in.

## Triggers

- **Admitting a guest** marks them as attended. **Undoing it** puts them back to ticketed, unless another entry of theirs close to that date still stands, and is audited.
- **An admitted ticket** can no longer be offered or sold on resale.
- **The kiosk clears itself** so names do not stay on screen: after 10 seconds for an admit, 30 for a stop or amber, and 60 for an open ID check or name search.
- **Every day** scans older than the retention period in Settings are deleted.
- **A data export** lists each scan the member is part of: time, verdict, lane, when it was undone, and whether they were the guest, the scanner or the one who undid it. It leaves out ticket codes and other people.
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
- **Ticket Tailor tickets are only as fresh as the last sync.** One bought, transferred or refunded at the door scans correctly only after the next sync. Tickets sold by Humans itself are read live.
- **Ticket Tailor has no undo.** If an entry were undone while its own scanner shows a check-in, the next sync would mark the guest as attended again.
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
