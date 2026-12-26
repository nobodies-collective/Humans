# Debt sweep — 2026-12-25

The run started at 00:00:41 UTC from `86a3bc655`. The work deadline was 12:00:41 UTC. Weekly quota stayed at 70% with a 26.99% cutoff.

## Ledger

Open rows fell from 2 to 1. Closed BUDGET-16 and added no rows. CENTRAL-114 remains deferred until TicketTailor retires. The web project still references TicketTailor and the two ticket models still coexist.

## Fixes

- `0fdc3dd47` keeps closed budget categories read-only for department editors and Finance Admins. The member edit gate and Finance Admin controls use the stored year state. The new regression failed for both roles before the fix. All 313 Budget tests and 45 Web architecture tests passed.
- `835b8d39d` completes Drive paths at the resolved root and drops the mutable root-completion flag. Reforge's `methodComplexity` entry for `DriveFolderPath.ResolveAsync` fell from 59 to 44 points and from CC 37 to 30. The batch lowered its parent score by 10 points, with an improved verdict and no suspicious improvements. All 802 Google tests passed.
- `63e571dd1` preserves the month and team filter when switching between the Calendar grid and list. The navigation regression failed before the fix. All 428 Calendar tests passed.
- `7dec01872` shares the tracked category lookup and the closed-year check used by category updates, deletes, and line creation. All 313 Budget tests passed.
- `be611499b` shares profile stub creation between profile and medical-condition edits inside the existing lock. Each edit still saves through its own path. All 1,053 Users tests passed.

Discovery section: Calendar.
Removal section: Users. The duplicate-code and unused-member searches covered all sections.

## Skipped candidates

- Finance transfer preparation, sweep orchestration, statement assembly and tax assembly still depend on ordered accounting steps. Shifts' management dispatch reflects the tool contract. Teams update validation precedes mutations, and MailerLite import shares deduplication and outcome state. Tickets' checkout and platform-status methods own payment transition and fulfillment sequencing. The DbContext ownership detector preserves the first diagnostic location by member shape. These candidates offered no safe change that met the Reforge acceptance criteria.
- The display-sort baseline had no actionable rows. DisplayName and ContactFieldType.Email checks still serve retained legacy data. The flash and view localization checks surfaced operator routes, shared or dynamic text, and the deliberately English Tour. Calendar and Tickets had no actionable TODO or HACK markers.
- Governance and Teams test-name baselines overlap open pull requests. The other test-name and dispatcher cleanup candidates were left under the production-first rule. Read-side cancellation matches reviewed have roles such as preventing an extra vendor request, permitting hosted startup, or keeping audit and job outcomes consistent.
- The open bug and tech-debt issue search surfaced the cross-section demo inventory in nobodies-collective/Humans#1434, which needs its own feature scope. Other duplicate blocks served different rules or transaction paths, including camp season state changes, event form parsing, survey actions, and early-entry actions.

Five substantive batches. No new public contracts or maintainer decisions. Work stopped after the actionable ledger and this run's eligible production candidates were worked. TicketTailor retirement and the test-maintenance backlogs remain open.
