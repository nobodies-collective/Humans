# Debt sweep — 2026-12-24 11:35 UTC

## Ledger

Open rows: 1 → 2. Closed none. CENTRAL-114 remains deferred because both order models are still present and TicketTailor retirement is the prerequisite. Added BUDGET-16 for edit controls shown on closed budget years. The working snapshot and mapping overlap nobodies-collective/Humans#1498, so the fix is deferred until that PR lands.

## Fixes

- `18c8b62e0` shares the meaning of working hours on the Shifts read model. Volunteer summaries, department coverage, urgency and workload use the same all-day rule. The stored duration and timing displays retain their existing semantics. All 1,166 Shifts tests passed.
- `18e51eb7e` removes duplicate service-account email parsing and fallback in the Google Workspace clients. The credential loader owns the lookup, and the two clients keep their cache and logging behavior. All 802 Google tests and 28 Monitor tests passed.

Discovery section: Budget (closed-year edit controls recorded as BUDGET-16).
Removal section: Google (credential parsing duplication); the whole-source identifier and duplicate-window searches also covered later sections.

## Reforge and discovery

The restored and built base scored 81,372 points. The nightly target was 203 points. A separate coverage aggregation experiment lowered its parent score by 9 points, one short of the 10-point acceptance floor, and was reverted.

The other score candidates retained were Finance transfer preparation and sweep orchestration (prior regressions), the Shifts management endpoint (one action-specific tool contract), Tickets checkout (payment and allocation lifecycle), Finance's statement and tax builders (ordered accounting state), Teams updates (authorization precedes mutations), MailerLite imports (deduplication and outcome state), and ProfileEmails (its builder still needs the internal external-login read).

The display-sort and TODO/HACK checks had no actionable entries. Existing operator feedback is exempt. Cancellation candidates protect timeouts, shared work or committed writes. The issue triage matched the open demo-data inventory; it needs separate feature scope. Standalone test-name work was not included. Other duplicate-window hits crossed distinct route handling, framework bindings, pagination contracts, or notification stages. Camp report event selection was checked and left as written because the extraction did not reduce code.

Pre-approved contract changes: none. Needs Peter: none new.
