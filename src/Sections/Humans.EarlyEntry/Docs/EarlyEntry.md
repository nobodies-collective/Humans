<!-- freshness:triggers
  src/Sections/Humans.EarlyEntry/**
  src/Sections/Humans.Camps/Section.cs
  src/Sections/Humans.Camps/Services/CachingCampService.cs
  src/Sections/Humans.Camps/Services/CampService.cs
  src/Sections/Humans.Shifts/Section.cs
  src/Sections/Humans.Shifts/Services/VolunteerTrackingExportService.cs
  src/Sections/Humans.Shifts/Services/ShiftEarlyEntryProjection.cs
  src/Sections/Humans.Teams/Section.cs
  src/Sections/Humans.Teams/Services/TeamService.cs
  src/Sections/Humans.Gate/Services/GateService.cs
  src/Sections/Humans.Scanner/Controllers/ScannerController.cs
  src/Sections/Humans.Tickets.Contracts/TicketStubInfo.cs
  src/Sections/Humans.Tickets/ViewComponents/MyTicketStubsViewComponent.cs
  src/Sections/Humans.Tickets/ViewComponents/TicketHoldingsViewComponent.cs
  src/Sections/Humans.Tickets/Controllers/TicketBuyController.cs
  src/Sections/Humans.Camps/Services/ICampManagement.cs
  tests/Humans.EarlyEntry.Tests/**
  tests/Humans.Integration.Tests/Controllers/EarlyEntryPageRenderTests.cs
-->
<!-- freshness:flag-on-change
  Re-read the provider fan-out contract: EE is derived data with no table of its own, so
  every invariant here is about who contributes grants.
-->

# Early Entry

## Purpose

Early Entry answers one question: may this human enter the site before the gates open, and from which day? Camps, build shifts and team projects each give people a reason to come early. This section brings those reasons together, so there is one answer per human.

**What good looks like.** A member sees their own date and trusts it. The gate sees the same date. Whoever plans arrivals sees how many people come each day, and spots humans holding early entry from more than one source, whose place could go to someone else.

**Deliberate choices.** This section keeps no list of its own; it reads the answer fresh from the places that gave it, so nobody has to keep two lists in step. When a human has several dates, the earliest counts. The downloaded roster has no legal names, because a file travels further than a page.

**Out of scope.** Deciding who gets early entry, which camps, shifts and teams each do for themselves; and letting anyone in, which is the gate's job.

## Invariants

- **EarlyEntry-1.** Only Board, Teams Admin, Early Entry Admin, Admin, and a role that an Admin gave this right, see everyone's early entry.
- **EarlyEntry-10.** Managing one team's early entry does not open the full roster.
- **EarlyEntry-2.** Only an Early Entry Admin or Admin can download the roster.
- **EarlyEntry-3.** The early entry roster page shows burner names and legal names.
- **EarlyEntry-11.** The downloaded early entry roster holds burner names only, never legal names.
- **EarlyEntry-4.** A human with early entry from several sources may enter from the earliest date.
- **EarlyEntry-12.** When a human has early entry from several sources, every source is listed.
- **EarlyEntry-5.** Working a build shift gives early entry from the day before the human's first confirmed build shift.
- **EarlyEntry-8.** The early entry roster and the Scanner's ticket card show which camp gave an early entry grant.
- **EarlyEntry-9.** The gate never shows who gave a guest early entry (Gate-16).
- **EarlyEntry-7.** Members see their own early entry on their own profile, with or without a ticket.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in human | See their own early entry on their profile and with their tickets |
| Gate and scanner staff | See the early entry of the human whose ticket they scan |
| Board, Teams Admin | Read the whole roster |
| Early Entry Admin | Read and download the roster; give, change and take away early entry on any team that has it enabled |
| Admin | All of the above, and can give the roster permission to another system role |

## Negative Access Rules

- Coordinators and camp leads **cannot** open the roster, even when they give early entry to their own people.
- Someone with only the Shifts Admin role **cannot** open the early entry roster.
- Board and Teams Admin **cannot** download the early entry roster.
- Members **cannot** see another member's early entry on that member's profile.

## Concepts

- **Early entry**: permission to enter the site before the gates open, from a given day.
- **Source**: why someone has it: a camp, a build shift or a team's project.
- **Roster**: everyone with early entry, one line per human.
- **Arrivals by day**: how many humans arrive on each day, and how many are on site by then, assuming nobody leaves.

## Triggers

- **Downloading the roster** writes an audit entry with the number of people and the date range.
- **A change to a camp, shift or team grant** shows the next time any page is opened.

## Architecture

**Owning services:** `EarlyEntryService`
**Owned tables:** none
**Caching:** none beyond one page load.

| Public interface | For |
|---|---|
| `IEarlyEntryService` | Who may enter and from when: Gate, Scanner, Tickets |
| `IEarlyEntryProvider` | Implemented by each section that gives early entry: Camps, Shifts, Teams |

What the code does on purpose, and a change could easily break:

- **The count of people on site covers everyone**, also when the page shows a date range, or people who came earlier would be missing.
- **The roster's address is `/Shifts/Admin/EarlyEntry`**, but it is not a Shifts page and Shifts roles do not open it.
- **Holding a team's early-entry permission on every team also opens the roster.** That is why Teams Admin can read it. Holding it on one team does not, and that is accepted as it is.
- **Camps gives no early entry while the event has no early-entry start date** in Settings.

## Reference

- Pages: `/Shifts/Admin/EarlyEntry?from=&to=` (roster and arrivals by day) and `/Shifts/Admin/EarlyEntry/Xlsx` (download)
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which other sections it reads
