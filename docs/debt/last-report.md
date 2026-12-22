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
`TicketOrder` and `TicketCheckoutOrder` still exist. TASKS-3 was completed in round 4. No related Campaigns candidates were split. No rung-14 work or reverts in rounds 1–4.

Discovery section: Auth (inspection started; not completed)
Removal section: YoungAdult (method-reference pass; broader removal review incomplete)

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

Cumulative substantive fixes: 9. No rung-14 reverts.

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

## Round 5 — Finance helper visibility

Score: internalWiderThanUse — five implementation helpers exposed beyond their
owning type are now private. No callers, signatures or behavior changed.

| Symbol | Rule points before → after |
|---|---|
| FinanceTodo.Accounts | 2 → 0 |
| FinanceTodoService.GetManualItemsAsync | 2 → 0 |
| FinanceTodoService.GetDailyDifferencesAsync | 2 → 0 |
| PleoBooking.IsSpend | 2 → 0 |
| Service.IsStale | 2 → 0 |

Reforge comparison against parent 65da31dc6: improved, 10-point drop, no suspicious
improvements; implementation shape unchanged. This is worth doing without the
score: these helpers are implementation details, not callable section APIs.
The bounded Finance search retained test-consumed helpers and Razor-consumed
Counted/Number. A generic Accounts search hit was checked and excluded as an
unrelated property, yielding the fifth eligible helper. No compatible candidates
were split. ProfileEmailsController's read-only dependency suggestion was rejected:
its builder needs a read absent from IUserService. No score batches reverted.

CENTRAL-114 remains deferred: both ticket order types still exist. Auth discovery
started after Audit (the previous night's section); no new defect was confirmed.
No external contract additions or behavior changes in this round.

Round 5 validation: Finance tests (801 passed), reforge comparison and diff checks.
Commit: `debt(finance): keep implementation helpers private`.
Cumulative substantive fixes: 9; hygiene-only closures: 0.

## Round 6 — Survey draft export

Closes nobodies-collective/Humans#1470. Peter's issue and all comments were read;
no open PR references it. Personal exports now include all of the member's
Identified responses, including saved unsubmitted answers. Each exported row
carries Submitted, with null SubmittedAt for a draft. Anonymous responses and
other people's responses remain excluded; results keep their submitted-only query.

The repository regression failed before the production change. Repository and
export-shape regressions now pass with all 706 Surveys tests. The initial suite
build caught a string-comparison analyzer error in the test; corrected and rerun.
Diff and suppression checks passed. No external contract additions or schema
changes. No related candidate split. Commit: `fix(surveys): export saved draft answers`.

The score rung reached its ten-unworkable-candidate limit (test/Razor/framework
consumers); no additional score batch attempted or reverted. Removal reference
checks found only live framework entries and local helper calls. Issue triage
used the 100-issue listing limit; eligible Peter-authored issue 1469 was completed in round 9; 1471 was completed
in round 8;
1472 was completed in round 7. CENTRAL-114 retains its retirement condition.

## Round 7 — Refuse ended-shift self-signup

Closes nobodies-collective/Humans#1472 (Peter-authored; full issue/comments read).
Both single and range self-enrollment now refuse shifts at or after their end.
A range containing an ended shift is refused before any rows are staged. Explicit
coordinator assignment remains allowed to record past work, with its existing
capacity/overlap rules and notification behavior. The refusal has all seven cultures.

The boundary and mixed-range regressions failed before the production change;
one second before end succeeded. All 1,152 Shifts tests pass after the change,
including past-shift coordinator assignment tests. The final regression theory
checks only refused cases, avoiding parameter-driven test branching.
No related enrollment candidates split; no schema or external contract changes.
Commit: `fix(shifts): refuse self-signup for ended shifts`.

Round 7 resource parity: 44 passed. Diff and suppression checks passed.

## Round 8 — Restricted budget amounts

Closes nobodies-collective/Humans#1471 (Peter-authored; full issue/comments read).
Budget's coordinator index omits restricted-group subtotals and category monetary
columns. Category names, restriction labels and permitted summary totals remain;
Finance Admin/Admin retain the complete view. Existing category access checks stay.
The bounded view search found the related amount displays in Finance-admin-only
views; those stay accessible to their intended audience. No compatible candidates
split. No strings, external contracts, schema or personal data added.

All 312 Budget tests pass, including rendered restricted-table assertions for both
access levels. The first run exposed an incorrect test selector (the empty action
header is td); corrected it to count all header cells, preserving the access and
amount assertions, then reran the suite.

Screen review uses tools/look-audit/out/debt-round8-budget: coordinator and admin,
1440px and 390px, all HTTP 200 at /Budget, zero horizontal overflow. Demo contains
no restricted group, so that state is verified by the rendered regression, not
claimed from screenshots. Unchanged phone breadcrumb R80 measurements are outside
this fix. Commit: `fix(budget): hide restricted amounts from coordinators`.

Round 8 screen review: blind and rule passes completed by a read-only reviewer;
no change-introduced blockers. Existing shared mobile header/help overlap and
negative-value conventions were verified outside this diff. Capture notes remain
in the ignored look-audit output; no screenshots published by this session.

## Round 9 — Provider email verification

Closes nobodies-collective/Humans#1469 (Peter-authored; full issue/comments read).
ExternalLoginService already forwards the verification claim correctly. Its shared
UserEmailService reconciliation now treats unverified provider addresses as plain
pending addresses through the existing AddEmail flow, including its audit entry and
normal mailed confirmation. Verified claims retain the existing tagged reconcile.
An unverified rename preserves the previously verified address/tag. An already
pending address stays untagged and can use its existing confirmation link.

The initial pending-address regression failed before the production change.
All 1,053 Users tests pass, including existing verified reconcile cases and new
pending creation, prior-address preservation and existing-confirmation regressions.
A read-only reviewer approved after verifying that an existing pending confirmation
link remains usable; a proposed repeated-email concern was not a regression.

AddEmail's public authorization gate remains; only its existing implementation is
shared privately with the provider-callback path. No new public contract or schema;
OAuthReconcileResult's AffectedRowId documentation now mentions pending rows.
No related reconciliation candidates split. Commit:
`fix(users): confirm unverified provider addresses by email`.

Round 9 architecture tests: 45 passed. Diff and suppression checks passed.
