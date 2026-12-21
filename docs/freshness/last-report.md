# Freshness sweep: 2026-12-20

**Mode:** diff (unattended)
**Previous anchor:** `967fc7b6`
**New anchor:** `50aaf855` (main)
**Diff window:** 363 commits, 5275 files. Most of the churn is style sweeps (one C# syntax style, no cancel signal on web requests, unused usings, SLOP fixes) and the weekly dependency bump. The behavior changes the docs had to catch up with: caller context and permission checks moving into services, NodaTime-only dates, Hangfire removed in favor of Cron, Store/Containers/Tickets keyed by event, assembly votes as secret ballots, the notification inbox tabs and the Admin Problems panel, Free Camping, Ticket Tailor retired, single-repo CI.

**Result:** 66 editorial docs and 6 mechanical entries updated; 2 husks pruned. `diff-mode.sh` passes 17/17; `run-all.sh` passes 7/9 (`dev-stats` and `reforge-history` skipped, see below).

## Updated automatically

- `dependency-graph`: regenerated.
- `authorization-inventory`: Governance, Store, Tasks, Consent and Workgroups maps corrected. Store and Tasks rows still described in-controller `Forbid()` checks that now live in services. The global inventory needed no change. Maps were spot-checked, not all read line by line.
- `service-data-access-map`: rollup table/context and cache inventory brought up to date; Shifts, Governance, Users, Tickets, Issues and Expenses maps corrected.
- `section-help-guides`: Shifts guide gains the copy-last-event's-shifts flow; City Planning help speaks of events, not years, and lists the Containers admin links.
- `section-help-content`: FAQ covers the shift approval/refusal notice and the Notifications tabs.
- `code-analysis-suppressions`: added the test-only `xUnit1051` and `xUnit1069` suppressions.
- Checked, no change: `about-page-packages`, `guid-reservations`, `mcp-tool-descriptions`, `assistant-prompt-lists`, `docs-readme-index`.

## Editorial drift fixed

- Guide: `Admin` (inbox tabs, Problems panel, delete on a member's behalf), `AiHelper` (menu labels), `Budget` (sync time, labels, Finance nav), `Calendar`, `Campaigns`, `Camps` (Free Camping), `CityPlanning` (per-event containers, placement), `Expenses` (No receipt, Self-endorsed), `Google` (reconciliation time), `Governance` (secret ballots, voting flow, results, Asociado criteria), `Issues` (area labels), `Onboarding` (account language), `Shifts` (approval notices, Monday summary, copy last event, dropped settings), `SigningIn` (erased address), `Store` (event-keyed), `Tickets` (backfill per event).
- Architecture: `conventions.md` (TransactionScope example, Holded contracts folder, two dead fetch-exception rows), `design-rules.md` (SystemDbContext location, repository example).
- `docs/sections/admin-shell.md` (sidebar groups, role rows, dashboard tiles), `docs/seed-data.md` (scrub-contacts seeder), `docs/features/global/global-search.md` and `Search.md` (privileged people search for Users Admin, Board and Admin), `src/Humans.Base/Docs/Base.md` (`CurrentUserId`).
- Sections: Audit, Auth, Backdoor, Budget, Calendar, Campaigns, Camps, Cantina, Debug, Development, EarlyEntry, Events, Expenses, Finance, Governance (+ assembly-votes), HiEvents, Holded-connector, Issues (+ issues-system), MailerLite, notification-board, Onboarding, Pleo, Rideshare, Roles, Scanner, Shifts (+ shift-management), Store (+ Store-feature), Stripe, Surveys (+ intro markdown, invitation copy), Teams, Tickets (+ accountant-donor-list, checkout, event-participation), Users (+ profile pictures), Workgroups. Mostly: caller/permission checks moved into services, Cron in place of Hangfire, `/api/backfills`, event-keyed pages, retired Ticket Tailor paths, derived audit-action lists replaced by pointers, issue refs qualified.
- `Users.md` has about 100 narrative invariants; only those near changed code were checked.

## Dead trigger globs

None (`verify-triggers.sh`: repaired 0, unresolved 0).

## Verifier repaired

- `authorization-inventory.sh` lost its handler-scan failure guard when the scan moved from `grep` to `find` + `awk`, and `diff-mode.sh` test 10 still probed `grep`, so it failed on `main`. The guard is restored and the test now fails the `awk` producer.

## Pruned

- `docs/plans/2026-08-07-fk-cut-inventory.md` (678 lines). Wheat migrated: `Users.md` gains "A `User` row is hard-deleted only when a signup rolls back", verified against `ExternalLoginService.TryDeleteOrphanUserAsync`, `AccountProvisioningService` and the `OAuthRenameCollisionBlocked` audit write. The rest is executed inventory, and its live rules already sit in `conventions.md`, Camps, CityPlanning, Email and Teams. `NoDestructiveMigrationOps.baseline.txt` still names the path next to its commit `deddd7b1f`, which stays followable.
- `docs/superpowers/specs/2026-10-19-users-decomposition-plan.md` (247 lines). All chaff: an executed move plan whose decisions already live in Users, Cantina and Debug docs.

## Flagged for human review

- `reforge-history` still cannot run incrementally, even with the restore added in nobodies-collective/Humans#1440. The CSV header lacks the six columns Reforge 0.38 adds, and the script rejects a schema change. Checkouts from 2–10 December also fail: `docs.csproj` did not load cleanly until `10c54bb4e`. A `--full` rebuild gets past both, but leaves out every day that fails. Before any rebuild, `generate-stats.sh` must read the CSV by column name: it reads by position, so the new columns would put wrong class and interface counts into `development-stats.md`.

The sweep's thirteen were answered on nobodies-collective/Humans#1436 and applied in nobodies-collective/Humans#1440.

## Proposed for review

None. All candidates resolved this sweep.

## Skipped (errors)

- `reforge-history`: Reforge 0.38 refuses an unrestored solution, and `generate-reforge-history.sh` snapshots an unrestored throwaway checkout, so every day failed. The CSV is unchanged.
- `dev-stats`: held back. Running it without the history CSV would record the weaker regex counts for every missing day, permanently.
- `dev-stats-json`: `pwsh` is not installed on this machine; the snapshot is unchanged.
