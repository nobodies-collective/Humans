# Debt sweep — 2026-12-22

Ledger: 5 → 1 open rows. Closed CAMPAIGNS-6, TASKS-1, TASKS-2 and TASKS-3; added none.

## Round 1 — Campaigns

Removed the unused redemption write contract, DTO, registration, service forwarding
method and repository implementation. Repository-wide consumer search found only
that chain and its tests. Removed the retired implementation's tests and updated
contract documentation. Existing stored redemption dates and their read/export
paths remain intact. No hygiene-only closures.

Validation: Campaigns tests (128 passed), Web architecture tests (45 passed), YAML parsing,
no remaining references to the removed symbols, and diff checks.
Commit: `debt(campaigns): remove unused redemption writes (CAMPAIGNS-6)`.

Pre-approved contract changes: none added. Removed unused `ICampaignWrite` and
`DiscountCodeRedemption` under the hard rule permitting cross-section writes only
when another section needs them.

Needs Peter: none identified this round.

Deferred: CENTRAL-114 retains Peter's January retirement condition; both
`TicketOrder` and `TicketCheckoutOrder` still exist. TASKS-3 was completed in round 4. No related Campaigns candidates were split. No rung-14 work or reverts.

Discovery section: not reached
Removal section: not reached (ledger work only)

## Round 2 — Tasks

TASKS-1: moved duplicate slug-or-id team resolution and pickable-event selection
from the web and MCP surfaces into the existing internal TaskService. Event
parsing stays in MCP; display sorting stays in the controller. Removed MCP's
now-unused team-service dependency. Both surfaces use the same event choices.
The regression covers withdrawn events being retained only for their own task.

Contract additions: none externally; ITaskService is internal (D2).
Split rationale: TASKS-2 concerns authorization enforcement and needs its own
review; TASKS-3 changes localized refusal semantics. Neither belongs in this
behavior-preserving lookup batch. No other lookup duplicates were deferred.

Cumulative substantive fixes: 4. No rung-14 work or reverts.

Round 2 validation: Tasks tests (464 passed), Web architecture tests (45 passed),
ledger YAML parsing and diff checks. Commit:
`debt(tasks): share team and event lookups (TASKS-1)`.

## Round 3 — Tasks visibility

TASKS-2: TasksAccess now owns assignment visibility and hidden-dependency
redaction. Web task/team request lists and MCP details share assignment filtering;
web details, MCP and timeline share dependency redaction. Surfaces retain sorting,
wording and the timeline's unfinished-blocker subset. Existing manager/non-manager
and hidden-dependency tests exercise both surfaces; no standalone tests added.
A read-only second reviewer approved the final diff and its preserved semantics.

The timeline sibling was found during final review and included before completion;
Tasks tests were rerun after expanding the diff. No related candidate was split.
TASKS-3 stays separate because it changes localized refusal semantics.
No external contract additions, schema or permission changes.

Round 3 validation: Tasks tests (464 passed), Web architecture tests (45 passed),
ledger YAML parsing, reference searches and diff checks. Commit:
`debt(tasks): centralize visibility projections (TASKS-2)`.

## Round 4 — Tasks status refusal

TASKS-3: an undefined status now returns Tasks_Refusal_InvalidStatus with text in
en, es, de, it, fr, ca and nl. A real missing task still gets the original answer.
The caller-facing regression failed before the production change and passes after;
it also verifies the task status stays unchanged. Existing authorization and audit
paths are unchanged. The bounded Tasks search found no equivalent mislabelled
status guards. No related candidates split, external contract changes or hygiene
closures.

Validation: Tasks tests (465 passed), resource parity (44 passed), ledger YAML
and diff checks.
Commit: `debt(tasks): distinguish invalid status refusals (TASKS-3)`.
