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

### Deciding entry

- **Gate-4.** Humans decides at the moment of entry; what the tablet showed never admits anyone.
- **Gate-5.** The gate admits only a valid ticket issued by Humans.
- **Gate-6.** Nobody is admitted until a general entry time is set for the ticket’s event in Settings.
- **Gate-7.** Before general entry, a guest comes in only if their early entry has started or a supervisor overrides.
- **Gate-9.** Photo ID is required for entry.
- **Gate-10.** A ticket is admitted once; a guest who goes out comes back in on the wristband.
- **Gate-11.** A ticket that is up for resale is not admitted.
- **Gate-12.** A child or companion ticket uses the early entry of its adult.

### Records

- **Gate-33.** Who made or undid a scan stays on record after their account is erased: scans are the venue's access record.
- **Gate-17.** An entry made by mistake can be undone, and the original record stays. Undo reverses attendance for the recorded event only if the guest has no other standing admit there. Legacy scans without an event can be undone without changing attendance.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Gate terminal account | The shared account on the gate tablet: scan, find by name, admit, override and undo with the PIN |
| Tickets Admin, Admin | The same, plus the arrivals report, undo with a reason, and the general entry time |
| Board | Scan and find tickets, and read the arrivals report |
| Supervisor | Not a role: whoever knows the shared PIN |

## Concepts

- **Scan**: one recorded decision about one ticket.
- **General entry**: the moment from which any valid ticket may come in.
- **Early entry**: permission to arrive before that, worked out by [Early Entry](../../Humans.EarlyEntry/Docs/EarlyEntry.md).
- **Green, red, amber**: admit, stop, get a supervisor.
- **Override**: a supervisor's PIN letting in someone the card did not.
- **Scanner** is a separate section with read-only ticket tools; it must never check anyone in.

## Triggers

None.

## Architecture

**Owning services:** `GateService` (scan, decide, undo, report), `GateAdmissionReads` (which tickets came in, for Tickets)
**Owned tables:** `gate_scan_events`, `gate_settings` (historical cutoff data)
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
