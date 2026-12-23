# Freshness sweep: 2026-12-23

**Mode:** diff (unattended)
**Previous anchor:** `50aaf855`
**New anchor:** `a1d2cd38` (main)
**Diff window:** 42 commits, 1095 files. Most of it is the section-doc rewrite, the `memory/` cut and logo files. The behavior changes to catch up with: Finance's To do page, votes outside a General Assembly removed, ballot shredding, the permission grid, `city_settings.RegistrationInfo` dropped, Cron no longer catching up after downtime.

**Result:** 13 editorial docs and 5 mechanical entries updated; nothing pruned. `diff-mode.sh` passes; `run-all.sh` fails only `dev-stats` and `reforge-history` (skipped, see below).

## Updated automatically

- `about-page-packages`: Anthropic, HtmlSanitizer and two OpenTelemetry versions.
- `dev-stats-json`: regenerated; the snapshot dated from 2026-11-05.
- `authorization-inventory`: Governance and Teams maps.
- `service-data-access-map`: Camps, Development, Finance, Governance, Grants, Tasks and Teams maps.
- `assistant-prompt-lists`: `fetch_section_doc` is described as a section's main doc, not a "long procedural guide".
- Checked, no change: `docs-readme-index`, `dependency-graph`, `guid-reservations`, `section-help-guides`, `section-help-content`, `mcp-tool-descriptions`. `code-analysis-suppressions` was not triggered.

## Editorial drift fixed

- `docs/guide/Admin.md`: wrong time for the nightly Google reconciliation, removed.
- `docs/guide/Budget.md`: restricted groups hide their amounts too.
- `docs/guide/Issues.md`: issues show under My work; there is no notice for a new issue or a reporter's reply.
- `docs/guide/Store.md`: the note that manual payments can't be entered yet, removed.
- `docs/sections/admin-shell.md`: Finance's To do tab.
- Auth `authentication.md`, Users `preferred-email.md`: a Google address is linked only when Google has verified it.
- Campaigns `data-model.md`: `RedeemedAt` is no longer written.
- `CityPlanning.md`: the note on the dropped registration text column, removed.
- `Cron.md`: a run is never "caught up after downtime".
- Finance `expense-reimbursement-process.md`: Humans reads its own copy of Holded's bank feed.
- `Governance.md`, Governance `routing.md`: the hourly job does not retry the voting-opened email; `/Governance` lists no open votes; ballots are cast from the voting flow.

Docs whose triggers matched only comments, formatting, demo data or other docs were not re-read in full.

## Dead trigger globs

None (`verify-triggers.sh`: repaired 0, unresolved 0).

## Generator repaired

- `scripts/dev-stats.ps1` counted one section, because sections now derive from `SectionBase`, and wrote the AI percentage as `78.0`, which the About page's integer field cannot read. Both fixed.

## Pruned

None. No plan is older than 30 days and no spec older than 60.

## Flagged for human review

The three decisions are on the PR, one comment each:

- Cron's Purpose says jobs run "also after the app was down"; Cron-8 and `CronScheduler` skip them.
- Board can read `/Store/Admin/Summary` but not the camp orders on `/Finance/ToDo`.
- `reforge-history` cannot catch up without a choice about the days that do not build.

Ledgered: TEAMS-18 and GOVERNANCE-19.

## Proposed for review

None. All candidates resolved this sweep.

## Skipped (errors)

- `reforge-history`: not run. The last sweep found that Reforge's snapshots have columns the CSV header lacks, and that 2–10 December do not load.
- `dev-stats`: held back, because without the history CSV it records weaker regex counts permanently.
