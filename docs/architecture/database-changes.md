# How we change the database

For anyone, person or agent, about to change a table, a column or the rows in them. This page says what the steps are and why there are so many. The atoms it links are the short triggers; the detail is here.

## Why it is this convoluted

Almost every database change in this repo is written by an LLM. An LLM will confidently write a migration that looks right and quietly loses data, and a deploy runs it with nobody watching. So the process is built, on purpose, as a chain of double checks: each step is small, each is checked by something other than the agent that wrote it, and the steps that can lose data need a person.

It is slower than it needs to be for a careful human. That is the point. Do not shorten it.

## The three kinds of change

**1. The shape of the database (tables, columns, indexes).**

- Change the model, then let `dotnet ef migrations add` write the migration, in the context of the section that owns the table. Every line is EF's and is committed as generated: [`no-hand-edited-migrations`](../../memory/architecture/no-hand-edited-migrations.md).
- A migration never changes data: [`no-data-backfills`](../../memory/process/no-data-backfills.md). A hook (`.claude/block-data-sql-hook.sh`) blocks an agent that tries.
- The database does not enforce business rules. Services do: [`design-rules.md`, *Storage rules*](design-rules.md#storage-rules).
- Each section has its own migrations and its own history table. At start-up the app applies them section by section, and takes a snapshot of the database first when anything is pending (Production and Staging).

**2. The rows (moving or fixing data).**

- Never by hand, in any environment: [`no-manual-db-writes`](../../memory/process/no-manual-db-writes.md).
- Never by a script that runs unseen, with one exception described under [Other deployments](#other-deployments). The section registers a backfill, and `/Debug/Backfills` shows every row it would change before an admin presses Apply. Each run is written to the audit log. Details: [Backfills](../../src/Sections/Humans.Debug/Docs/features/backfills.md).

**3. Removing something (a column, a table, rows, stored files).**

- Its own PR, marked destructive, with a written case, evidence that nothing uses it, and Peter's yes for that one drop: [`destructive-drops-need-approval`](../../memory/architecture/destructive-drops-need-approval.md).
- Taking code off a column does not mean dropping the column. The property override and the read sweep complete a decoupling; the drop is separate, optional and never in the same PR.
- A check keeps a list of every destructive step in the migrations, so a new one cannot slip in unlisted (`NoDestructiveMigrationOps.baseline.txt`).
- Not during the event: [`event-deploy-freeze`](../../memory/process/event-deploy-freeze.md).

## Generating a migration

Every `dotnet ef` command names its context. The context class is the snapshot's file name minus `ModelSnapshot`, which is not always the section name (Consent is `LegalDbContext`).

| Context | `--project` | `--output-dir` |
|---|---|---|
| A section's (`StoreDbContext`, …) | `src/Sections/Humans.<Section>` | `Data/Migrations` |
| Platform (`SystemDbContext`) | `src/Humans.Web` | `Migrations/System` |

```bash
dotnet build src/Humans.Web -v quiet
dotnet ef migrations add <Name> --context <C> --output-dir <D> --project <P> --startup-project src/Humans.Web
dotnet ef migrations has-pending-model-changes --context <C> --project <P> --startup-project src/Humans.Web
```

- **EF generated the wrong thing?** While yours is still the newest in its context: `dotnet ef migrations remove --context <C> --project <P> --startup-project src/Humans.Web`, fix the model, rebuild, add again.
- **Diff the snapshot after every EF run.** It changes only what your model change explains, only in the context you named. An empty migration body does not prove a clean snapshot, and `migrations remove` does not undo a snapshot rewrite. If you can't explain the diff, stop.
- **Merged main after generating?** `migrations remove` would walk back through main's migrations. Run [`/ef-regen`](../../.claude/skills/ef-regen/SKILL.md). Regenerating before merging main is cheaper.
- **A new context** needs its design-time factory at `Data/<Context>Factory.cs`, or CI never checks it.
- **A code-only change** (a navigation property goes, the column stays) needs no EF run.
- **A required column Peter asked for** on an existing table declares its default in the model too, so model and database agree. `PhysicalDefaultParityTests` is the backstop.
- **Before committing,** run the [`ef-migration-reviewer`](../../.claude/agents/ef-migration-reviewer.md) agent and resolve each CRITICAL finding by regenerating.
- If the tools can't produce what you need, ask Peter.

## Dropping something: the gate

Covers columns, tables, indexes, constraints, foreign keys, persisted files and external one-way state. Code, views, resx and tests are exempt: `git revert` restores them. No production soak is required. Every drop needs:

1. **A written description** of the object, its table and what it held.
2. **Evidence it holds nothing in use.** A column dead in today's code can hold rows a past release wrote. Pickaxe the history for every assignment (`git log -S 'RawPayload =' --pickaxe-regex -- '<paths>'`), read each hit, and report it in the PR. If the object was replaced, the replacement has shipped and carries the traffic.
3. **Peter's written approval for that drop.** An LLM never approves its own, infers approval from a general instruction, or stretches an earlier one.
4. **Its own PR**, titled `⚠️ DESTRUCTIVE`, labelled `db:Destructive`, opening with a caution banner. Nothing auto-merges it.

**Standing approval.** The only one: a legacy column or table replaced through a registered backfill. Production reports the backfill's key `done: true` (quote it, with the date read), the retirement PR is merged and deployed, and the drop is its own generated PR whose baseline entry cites both. Peter still merges it. That reading covers one database; [Other deployments](#other-deployments) is a separate check, and what a copy read is dropped only once a retired handover names the drop as its `Before`. Hold when evidence is missing.

**Check that `Down()` would run.** For a non-nullable string EF scaffolds `defaultValue: ""`, an error on `jsonb`. Don't hand-fix it: note the broken rollback in the approval.

**The baseline is the approval ledger.** `NoDestructiveMigrationOpsRule` fails any `Drop*` in an `Up()` that is not in `NoDestructiveMigrationOps.baseline.txt`, and any entry without an `Approval:` + `Evidence:` pair (or `Pre-existing:`) naming every identifier in the locator.

## Removing a whole section

A deleted section takes its `DbContext` and all its migrations with it, once production's `/Debug/DbVersion` shows its last migration applied and nothing pending. No stub project stays. Ship the drop with the section's removal, then delete the project in a follow-up. First move the stored names that must keep resolving (audit actions, notification sources) to their retired lists, and remove the section's destructive-op baseline lines. A section that a registered handover still reads or writes stays.

## During the event

From build week to the end of strike, no deploy carries a pending migration, not even an `AddColumn`: a bad one crash-loops the only instance. Code-only deploys are fine. If a schema change cannot wait, Peter says go and all of these hold:

- An admin who can reach the server is awake and knows the deploy is happening.
- Before: `docker exec $APP ls -l /app/db-snapshots` shows earlier snapshots on a mounted volume.
- After: a snapshot with this deploy's timestamp is there.
- The person deploying has already read the [restore runbook](../database-restore-runbook.md).
- It is not a peak hour (gate opening, scanning surge, shift changeover).

## Checks a later run can read

A repair or cleanup whose completion on production matters later must be readable by a run, through an MCP tool or an API, behind the same permission as its page. Prefer a registered backfill, which already reports itself. Never hand Peter SQL to run, read-only included, and never ask him to open a production page a run could read.

## Moving data from an old place to a new one

This takes three PRs, each proven before the next:

1. **Move.** Add the new place. Register the copy into it. Code reads the new place and falls back to the old one.
2. **Retire.** Once production reports the copy done (`GET /api/backfills`), the next PR deletes the fallback. The handover stays registered and is marked `Retired`. If the copy was a code migration, the same PR replaces it with a retired handover under its key.
3. **Drop.** Remove the old place, under the rules for removing something. The handover names that migration as its `Before`.

Write the copy as a **handover**: a `Handover` registered by the section that owns the new place (`ISectionHandovers`). It carries a query for the rows still to move, the statements that move them, the migrations it runs after and the drop it runs before. It decides every row by itself, because on other deployments nobody is there to settle a clash. When the move needs the app's own code to run on ours, register that as a **code migration** (`ISectionBackfills`); start-up cannot run it, so it, its fallback and the old place stay until a handover replaces it.

A file needs no copy when only its name depends on the old place: store the file's key in the new place and leave the file where it is (`users.profile-pictures-by-user-id`).

## Other deployments

Other groups run Humans from this code. Nobody presses our button on their database, so "production reports done" says nothing about them. They update to the latest version now and then, from whatever version they were on, and it has to work: **no version is ever a required stop** (Peter, 2026-12-23). Their databases change only through what start-up does by itself:

- Start-up applies each section's migrations one at a time and **holds a drop that a retired handover names as its `Before`** until that handover has run.
- It then runs the copy: the same statements our button ran, in one transaction, with one audit entry per changed row. This is the one allowed exception to "nothing changes data unseen" ([`no-data-backfills`](../../memory/process/no-data-backfills.md)). On our own deployments the button already ran it, so it finds nothing to do.
- If a migration or a copy fails, or the chain cannot move, start-up **stops** and the app serves only a fixed "Humans is stopped" page (the reason is in the server log, on the `Start-up halted` line), the one exception to [`no-startup-guards`](../../memory/architecture/no-startup-guards.md). It never retries in the background. The snapshot taken before the first change is what you restore.
- A build check (`HandoverRegistrationTests`) fails when a later migration changes a table a handover touches without the handover being moved along with it, and an agent hook blocks raw data SQL written anywhere but a repository or a handover.

`UpgradeFromOldVersionTests` starts today's app on old databases with nothing moved, and checks that the data arrived. A new retired handover adds its old rows there. Copies whose code was deleted before 2026-12-19 are not covered (Peter, 2026-12-19: "we don't add any additional history").

The migration chains are not flattened: an older database could no longer get through.

If you run your own deployment: update by starting the app, never with `dotnet ef database update`; try the update on a copy of your database first; restoring is described in the [restore runbook](../database-restore-runbook.md).
