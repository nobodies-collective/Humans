<!-- freshness:triggers
  src/Sections/Humans.Debug/**
  src/Humans.Base/ViewComponents/AdminNavComposition.cs
  src/Humans.Web/Middleware/ClientStatsMiddleware.cs
  src/Humans.Web/Services/ClientStatsTracker.cs
  src/Humans.Web/Program.cs
  src/Humans.Base/Interfaces/ISectionBackfills.cs
  src/Humans.Base/Interfaces/ISectionHandovers.cs
  src/Humans.Base/Hosting/DatabaseMigrationHostedService.cs
-->

# Debug

## Purpose

Debug shows the people who run Humans how the app itself is doing: errors, speed, settings, the database, and what browsers visitors use. It also gives Board an overview of the community in numbers, on the admin dashboard.

**What good looks like.** When a member says something is broken, an operator finds the error in a minute without access to the server. Board sees how many people are active, have a ticket or took a shift, without anyone making a list of names.

**Deliberate choices.** Board may read everything here and change nothing. Most figures are kept in memory and start again at every release, because they are for looking at today, not for keeping. Moving old data to a new place is done by a person who has seen every row first, not by a script nobody watches; only a retired [handover](features/backfills.md) runs by itself, at start-up.

**Out of scope.** The jobs and their runs (Cron), problems that need a decision (Problems), who changed what (Audit), and the design reference (Development).

## Invariants

- **Debug-1.** Only Board and Admin can open a Debug page, and only Admin can change anything there.
- **Debug-2.** Secret settings follow the [application-wide display rule](../../../../docs/architecture/design-rules.md#application-wide-invariants).
- **Debug-3.** The two addresses open to everyone show only names of database changes and counts, never anything about a member.
- **Debug-4.** A backfill shows every row it would change before an Admin applies it, and each one applied is audited.
- **Debug-5.** Visitor statistics hold no user, address or other way to recognise a visitor.
- **Debug-6.** The error list, which does hold addresses and signed-in users, is kept in memory only and never saved.
- **Debug-7.** The community figures are counts; no names, addresses or lists of people reach the browser.
- **Debug-8.** When a figure behind the community numbers cannot be read, the whole card says so, so that nobody plans on numbers that are wrong.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board, Admin | Read every page, the community card on `/Admin`, and the logs through the agent tool `logs` |
| Admin | Apply a backfill. Reset the database and cache statistics |
| Anyone | Read the migration status at `/Debug/DbVersion` and the backfill counts at `/api/backfills` |

## Negative Access Rules

- The Board **cannot** apply a backfill or reset statistics.
- Any other role **cannot** open a Debug page.

## Concepts

- **Backfill**: moving data from an old place to a new one, started by an Admin. See [backfills](features/backfills.md).
- **Client stats** and **HTTP errors**: [who visits with what](features/client-stats.md), and [which requests failed](features/http-errors.md).
- **Timings**: how often and how long the measured operations ran since the app started.
- **Community**: the card with numbers about members. See [community](features/debug-community.md).

## Triggers

- **Applying a backfill** writes an audit entry with its name and the number of rows. The other Debug actions write none.

## Architecture

**Owning services:** `BackfillService` (lists and applies the backfills sections contribute), `UserSetMembershipCalculator` (community figures)
**Owned tables:** None: the figures come from memory, the database's own statistics and other sections.
**Caching:** none.

Debug has no public interface. Sections contribute through `ISectionBackfills` and `ISectionHandovers`, which live in Base.

What the code does on purpose, and a change could easily break:

- **`/Debug/DbVersion` and `/api/backfills` are open** because deployment tools and other installations read them.
- **A backfill runs the owning section's code.** Debug never touches another section's data itself.
- **The instructions on the configuration page come from the section that owns the setting.** Facts nobody checked are marked "Not verified".
- **New diagnostic pages go under `/Debug`**, never under `/Admin`.
- **HTTP errors do not go to the log**, or a flood of bots would push out the real warnings.

## Reference

- [Routes](routing.md): every page
- [Backfills](features/backfills.md), [client stats](features/client-stats.md), [HTTP errors](features/http-errors.md), [community](features/debug-community.md)
- [Authorization](authorization.md): who may call what
