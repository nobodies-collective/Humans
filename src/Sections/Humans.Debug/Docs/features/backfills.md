<!-- freshness:triggers
  src/Humans.Base/Interfaces/ISectionBackfills.cs
  src/Humans.Base/Interfaces/ISectionHandovers.cs
  src/Humans.Base/Hosting/DatabaseMigrationHostedService.cs
  src/Sections/Humans.Debug/Services/BackfillService.cs
  src/Sections/Humans.Debug/Controllers/BackfillsController.cs
-->
<!-- freshness:flag-on-change
  How a section registers a backfill, how an admin applies it, and what the public counts show.
-->

# Backfills

When a section moves data to a new place, the old rows have to follow. `/Debug/Backfills` is the one screen for that. The rules for the whole move, from copy to drop, are in [database changes](../../../../../docs/architecture/database-changes.md).

## User Stories

### Apply a backfill

As an Admin, I open Backfills, see what a backfill does and every row it still has to change, confirm, and apply it. Afterwards nothing is pending, and the page says Done.

- Board can read the page, but cannot apply.
- Applying twice is safe: the second time finds nothing to do.
- The audit log names the backfill, the number of rows and the Admin.

### Know when a backfill is done

As the person preparing the clean-up that follows, I read `/api/backfills` of the live site. It lists each backfill's name, its pending count and whether it is done, and never a row, name or address.

## How a section adds one

- **Plain SQL is enough:** a `Handover`, through `ISectionHandovers`. It is on the page until it is marked `Retired`. From then on the app runs it at start-up wherever it has not run yet; if that fails, the app does not start.
- **It needs the app's own code:** a `Backfill`, through `ISectionBackfills`. It returns every pending row, not a sample.

The copy itself always runs inside the owning section. A handover also writes one audit entry per changed row.
