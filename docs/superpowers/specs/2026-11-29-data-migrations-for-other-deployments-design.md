# Data migrations that reach every deployment: design

**Status: direction chosen by Peter on 29 Nov 2026; handovers are built. On 23 Dec 2026 Peter ruled out any version a deployment must stop on, so every move is a handover and nothing else.** Worked out by Peter and Claude on 28 and 29 Nov 2026. How we handle database changes today, and why, is in [`docs/architecture/database-changes.md`](../../architecture/database-changes.md).

Words used here:

- **Section**: one part of the app that owns its own tables and its own list of migrations (its **chain**).
- **Data migration**: code that copies or fixes rows, shown on `/Debug/DataMigrations` for an admin to review and apply. Not an EF migration.
- **Drop**: an EF migration that removes a column, a table or rows.
- **Other deployment**: anyone running this code on their own database.

## Problem

Other groups now run Humans in production. They deploy whatever commit of main they pulled, with no releases and no version numbers.

When we move data from an old place to a new one, we do it in three PRs:

1. **Move PR.** Adds the new column or table and registers a data migration (`ISectionDataMigrations`). The page `/Debug/DataMigrations` lists every pending row and an admin presses Apply.
2. **Retirement PR.** Once production reports done, deletes the copy code and the fallback that still read the old place.
3. **Drop PR.** Drops the old column or table. This runs by itself at start-up, on every deployment.

"Production reports done" proves something about our database only. On any other deployment where nobody pressed Apply:

- after the retirement PR, the data still sits in the old place but no code reads or copies it, so members see it as gone;
- after the drop PR, the column is dropped at start-up and the data is lost. The only way back is the pre-change snapshot, which is taken only in Production and Staging mode and sits on the same server.

About a dozen migrations went through all three steps between 22 October and 21 November 2026. Nine are registered now and are next.

Two more facts shape the design:

- Each section has its own migration chain. Start-up runs one section's whole chain, then the next section's, in name order. A move from section A to section B needs "add in B, copy, drop in A", and nothing today ties B's chain to A's.
- The chains were flattened once, on 9 August 2026. They are not flattened again: a database older than the new baseline could not get through.

## What we want

- We keep our flow. Peter presses the button and sees every row first.
- On every other deployment the same copy happens by itself, in the right order, with nobody pressing anything.
- A deployment can update across hundreds of PRs in one go. No "deploy X before you may deploy Y", ever.
- One copy of the logic. What other deployments run is what we ran on our own data.

## The design in short

There are two kinds of change.

| Kind | Us | Every other deployment | When it can be retired |
|---|---|---|---|
| Plain drop, nothing worth keeping | as today | as today | any time |
| **handover**: a copy that SQL can express | button runs the SQL early | the same SQL runs at start-up, after the add and before the drop | any time |

A copy written as app code (`ISectionBackfills`) runs only from our button, so it is not retired, and what it reads is not dropped, until a handover replaces it.

## handovers

### Registering one

The move PR registers the copy in the section that owns the new place, with:

- its key, as today (`camps.registration-info-from-city-planning`);
- a query that lists the pending rows, for the page;
- the copy statements, in order. They take no parameters: time and new ids come from the database. They must change nothing for rows already moved. Each returns one row per change with the columns an audit entry needs (`action`, `subject_type`, `subject_id`, `description`), and the registration lists the audit actions they may return;
- a hook that runs after a button press, in which the section reloads its own cached data. The statements do not go through the section's services, and there is no shared way to reload a section's cache.

The page works as today: it shows the pending rows and an Apply button. Apply runs all of the copy's statements inside one Postgres transaction, writes one audit entry per returned row with the admin as actor, and calls the hook.

### Retiring one

The retirement PR deletes the fallback read, as today, and marks the registration as retired, which takes it off the page. The registration stays, and from then on start-up runs the statements by itself. No extra migration is generated for this (Peter, 29 Nov 2026: an empty migration per copy would double the migration files).

The registration says two things about order:

- **After.** For each section the statements read or write, the migration that must be applied first, named by section and migration id (`Teams`, `20261120101500_...`). Without this a new install fails: Governance runs before Teams by name, so a Governance copy would read a `teams` table that does not exist yet.
- **Before.** The drop of the old place, added by the drop PR. A drop here means anything that removes what the copy reads: a dropped column, a dropped table, or deleted rows (EF generates a row delete when seed rows are removed from the model). Several copies can name the same drop; the drop waits until every one of them has run.

How start-up uses them:

- Repeat until every section finishes:
  1. Advance sections in name order, as today. A section pauses just before any pending drop named by a retired copy that has not run yet.
  2. Run every retired copy whose "after" migrations are all applied and whose "before" drop is not yet recorded in history (in deterministic key order, or after another copy if declared). Each copy runs all of its statements inside one Postgres transaction.
  3. Any drop whose copies have all run is now unblocked for the next pass.
- If a full pass makes no progress, start-up halts on the diagnostic page below naming the stuck migrations and copies.
- A copy whose drop is already recorded in the old section's history is skipped for good. That history is the record; there is no extra table.
- Every copy runs its pending query first, with or without a drop. If zero rows are pending it does nothing (no write, no snapshot). If rows are pending, start-up takes the pre-change snapshot first (if not already taken this boot, recording pending copy keys in the snapshot's `.migrations` frontier so a failing retry carries the rollback snapshot forward) and then runs the copy in one transaction. That keeps retirement PRs protected by a snapshot before their drop PR ships, and keeps steady-state restarts read-only.

On our deployments the statements return no rows, because the button already did the work. If they do return rows on a database we believed was done, that is logged as a warning.

Because a copy runs against the tables as they are once its "after" migrations have run (and before its paused "before" drop), a later PR that reshapes a table a copy reads or writes updates the statements and bumps that section's "after" migration id in the same PR. An architecture test in `Humans.Web.Tests` enforces this against the tables each registration's SQL names (`HandoverRegistrationTests`, built):

- every "after" / "before" migration id must exist;
- any migration with `DropTable`, `DropColumn`, `RenameTable`, `RenameColumn`, `AlterColumn`, `DeleteData`, `UpdateData` or `CreateTable` targeting a declared table (and not at or before the copy's "after" in that section) fails the build unless it is listed in "before" or the copy is updated with it.

`dotnet ef database update` would apply a drop without its copy. The adopter guide says updates happen by starting the app, never by that command. Because `build.yml`'s `verify-migrations-apply` and `SectionMigrationRunnerTests` run each context against its own isolated empty database (and `dotnet ef` skips copies), `Humans.Integration.Tests` also runs the full multi-section start-up against one shared empty Postgres database on every code PR.

**The open technical risk.** Today the runner tells EF "apply everything". Pausing means "apply up to here", and when EF is given a stopping point it undoes every applied migration above that point. On a database that already applied a later migration (a drop merged late, with an older id), that would run other migrations backwards. So the runner needs its own way to apply one migration at a time that never undoes anything. This is built and proven first, before anything else in the plan, covering EF Core 10 / Npgsql's real internals — finalizing `migration.TargetModel` with `IModelRuntimeInitializer`, keeping `MigrationCommand.TransactionSuppressed` DDL outside transactions while wrapping all other commands plus the `__EFMigrationsHistory` insert in one transaction, holding `IHistoryRepository.AcquireDatabaseLockAsync()` across rolling-deploy overlap, and calling `ReloadTypes()` when types or extensions change — with the test "a late-merged drop below an applied migration undoes nothing". Built and proven on 29 Nov 2026: `SectionMigrationRunner.ApplyAsync`, tested by `SectionMigrationRunnerStopTests`, which fails when EF's own stopping point is used instead.

### Audit

Rows returned by a copy that ran at start-up are written to the audit log right after that copy's transaction commits, with the job named as actor.

Because `AuditLogRepository` writes through `AuditLogDbContext` (compiled against `HEAD`'s schema) and opts out of ambient transactions, `Audit` must reach `HEAD` before any copy runs. So no copy names a drop on an `Audit` table as its `Before`: `Audit` paused at a drop followed by a later `Audit` migration would deadlock every copy trying to write audit rows.

### When the statement fails

Start-up stops there, before the drop, and the copy's transaction rolls back cleanly. Peter, 29 Nov 2026: if going on would break somebody's data, stopping is right. The pre-change snapshot has already been taken (either because a migration was pending or because a no-drop copy had pending rows), and its `.unfinished` marker stays in place. The deployment needs a fix from us.

Instead of letting the full app continue booting (which would warm caches against unmigrated tables, start Hangfire jobs, and mark the snapshot complete), `DatabaseMigrationHostedService` throws a dedicated `StartupHaltException`. `Program.cs` catches it and starts a minimal standalone fallback host — no DbContexts, no caches, no Hangfire — that logs the cause at `Critical` and returns HTTP `503` on `/health/ready` and all app routes with one fixed page; what stopped and which step is only in the log (Peter, 6 Dec 2026: the page is public). On `/health/live` (the container `HEALTHCHECK`): a failing handover, or any failure after the database has changed, returns `200`, so orchestrators like Coolify stop the old container and swap traffic to the `503` halt page instead of leaving the old app running against a half-migrated database.

The adopter guide tells other deployments to update a QA copy of their database first; that is their test.

## Moves that need judgment

Some copies looked like they needed the app's code: matching email addresses, settling two roles with one name, following a merged account to its survivor, moving files. All of them are written in SQL. The rules that make it work:

- **Every row gets an answer.** Where the app would have refused and left the row for a person, the statement picks the safe outcome: join the matching role, or keep both under different names; give a contested address to nobody.
- **Files stay where they are.** The database stores the file's key, so a file whose name depended on a dropped column is still found.
- **Order between copies** is declared with `AfterHandover`.

### The migrations of 29 Nov 2026

| Migration | Note |
|---|---|
| `camps.registration-info-from-city-planning` | reads City Planning's and Settings' tables, both later by name, so it waits for them; distinguishes `NULL` (fallback) from `''` (explicitly cleared) and skips blank sources |
| `auth.role-renames` | one update with a fixed list of old and new names |
| `teams.retire-governance-bodies` | two updates in one transaction; one audit row per member |
| `users.leftover-merge-requests` | deletes each pending `user_emails` row (`PendingEmailId`) and marks the merge request rejected in one transaction; `ResolvedByUserId` stays `NULL` |
| `governance.body-links-from-teams` | reads Teams' and Google's tables, writes two Governance tables |
| `auth.end-retired-roles` | ends the roles on a list of retired names fixed in the statement |
| `teams.remove-governance-body-roles` | two deletes, one audit row per holder and per role. The code version also re-synced the Coordinators team for holders of a management role; that sync only counts teams that are not system teams, so there was nothing for it to do here |
| `budget.audit-log-to-audit` | copies every row; the daily clean-up then deletes those past the retention period |
| `users.legacy-identity-emails` | only for accounts with no confirmed address, so an address its owner removed never comes back |
| `teams.move-roles` | clashes with roles already made in Roles are settled in the statement |
| `users.profile-pictures-by-user-id` | stores each file's key; no file moves |

One more copy sits outside the page: the Google sync history copy (`IGoogleSyncHistoryMigrationService`), which reads six `audit_log_entries` columns that are to be dropped. Peter, 29 Nov 2026: those six columns can be dropped ahead of this design, since the one other deployment does not use Google. They were dropped on 29 Nov 2026.

The five handovers were written as code and several are already done on production. Their SQL versions will be new and will not have run on our real data. Each gets a test against a database seeded with old-shape rows, and a run on a preview database, before it is retired. From then on every new copy is SQL from its first day, and the button is its first real run.

## First case: the governance bodies (PR #2775)

PR #2775 is the retirement PR for two migrations, and the PR after it deletes the three team rows. It is the hole described under "Problem", about to happen:

- `governance.body-links-from-teams` copies each body's Google group address (from `teams`) and its Google files (from `google_resources`) into `governance_body_links` and `governance_body_files`.
- `teams.retire-governance-bodies` deactivates the Board, Asociados and Colaboradores teams and ends their memberships.
- Next PR: an EF-generated migration deletes the three seed rows from `teams`.

On a deployment where nobody pressed Apply, #2775 as it stands leaves the three bodies in Governance with no Google group and no files, and leaves the three teams active with their members. The next PR then deletes the team rows, and the group address that lived on them is gone (and `ON DELETE CASCADE` deletes active memberships with no audit trail).

Under this design the same work becomes:

1. The migrations are converted to handovers while still on the page (built: all three, including `teams.remove-governance-body-roles`). Production already reports them done, so the button shows nothing pending for us.
2. #2775 becomes the first retirement the new way: the page entries and fallback code go, the two registrations stay. The links copy runs after the Teams and Google migrations that created what it reads.
3. The row-delete migration in Teams is named as "before" on **both** `governance.body-links-from-teams` and `teams.retire-governance-bodies`, so both run before the rows are deleted and both are skipped for good once the delete is in Teams' history.

A deployment that pulls all of it in one go then runs: Google's and Governance's chains; Teams up to the row delete, where it pauses; the links copy and the deactivation; the row delete. This is the first test of the start-up changes, including a new install, where the seeded teams have no Google links and the copy writes three empty rows.

#2775 merged first (2026-12-02), with the two migrations deleted outright. The start-up build brings them back as handovers already marked `Retired`; `teams.remove-governance-body-roles` stays on the page.

## What happens in each case

- **New install.** Each copy waits for the tables it reads, then runs on empty or freshly seeded tables. The seeded governance teams mean a few steps do real work on a new database; that is expected.
- **Updates now and then.** A handover runs at the start after its retirement was pulled. Until then the fallback reads the old place.
- **Updates across hundreds of PRs at once.** Every add, copy and drop runs in order in one start.
- **Us.** Button first, setting off, drop approvals unchanged (`destructive-drops-need-approval`). The start-up run later changes nothing.
- **Rows that became pending again after we pressed.** The start-up run moves them, and logs a warning.
- **Rollback.** Restore the snapshot.

## Rules this changes

Peter's answers of 29 Nov 2026 are noted. The atoms are updated in the PRs that build the matching part.

- `no-data-backfills`: **allowed.** This is the exception: data changes run with nobody watching on other deployments. On ours the review and confirm page still comes first, so for us the automatic run should never do anything.
- "Never touch another section's tables": **allowed for copies.** A copy moves data from one section's table to another's, so it has to touch both. Peter: these exist only for migrations and stand outside the other rules. The hard rules file is his to edit if he wants it written there.
- `no-startup-guards`: **allowed** where going on would break data: a failing handover halts before caches or Hangfire start and shows the diagnostic page.
- `no-hand-edited-migrations`: untouched. No migration file is written or edited for a copy.
- The agent hook `.claude/block-data-migration-hook.sh` only looks at migration files, so it would not see copy statements. It is widened (built) to block raw-SQL DML (`ExecuteSql*`/`SqlQuery*` carrying `UPDATE`/`INSERT`/`DELETE`) outside repositories and the handover registration path.
- `removed-section-migrations`: a section a copy reads from is not deleted.

## Plan

One branch, one PR, one commit per phase.

1. **Start-up.** Proven first: applying one migration at a time without ever undoing one (including model finalization, `TransactionSuppressed`, advisory lock and type reload). Then: the multi-pass pause/copy loop, transactional copy execution, no-drop pending-check snapshot gating, and the standalone `503` diagnostic fallback host on `StartupHaltException`.
2. **Handovers on the page.** Registration with pending query, declared tables/columns, copy statements and reload hook. Apply runs them in one transaction, audits each returned row and calls the hook. Audit rows for copies that ran at start-up. The build check in `Humans.Web.Tests` and the shared-DB multi-section integration test.
3. **Convert the five** to handovers, each with its seeded test, starting with the two in PR #2775. Retire them as production reports done.
4. **Convert the rest** (23 Dec 2026): the four that had been left as code, and a test that starts the app on old databases with nothing moved (`UpgradeFromOldVersionTests`).

Until phase 2 is on production, none of the nine current migrations is retired. That includes PR #2775.

Tests kept to behaviour: a drop waits for every copy naming it when a copy's section is later by name; chained multi-round waits settle or halt on a cycle; a copy waits for a table in a later-named section; a failing multi-statement copy rolls back atomically and halts on the `503` fallback host before the drop (with caches and Hangfire stopped and `.unfinished` snapshot preserved); a copy that already ran changes nothing and a no-drop copy takes no snapshot when zero rows are pending (and takes one when pending); a late-merged drop undoes nothing.

## Considered and dropped

- **Drop nothing; every copy stays code and runs by itself after start-up.** Much less to build: no SQL versions, no pausing, no change to how start-up applies migrations, and other deployments run exactly the code we ran. But every old column, row and fallback read would stay for good. Peter chose handovers on 29 Nov 2026.
- **Running the code copies by themselves, with a tag to stop at for each retirement.** Peter does not want "X before Y" stops.
- **Versions every database has to stop on once ("checkpoints").** Listed for the four code migrations from 19 to 23 Dec 2026, when Peter ruled them out: people upgrade to the latest now and then, and that has to work.
- **Writing the SQL only at retirement.** A second copy that never runs on our data.
- **One chain for all sections, sorted by timestamp.** Breaks a new install on today's history (Finance's and Holded's old migrations create the same tables and only work in name order), and EF would undo migrations that were merged late.
- **A separate log table for copy steps.** The drop in the old section's own migration history is the record.
- **An empty generated migration to mark each copy's place.** Doubles the migration files.
