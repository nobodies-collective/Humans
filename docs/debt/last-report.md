# Debt sweep — 2026-12-24

Ledger: 3 → 1 open row. Closed GOVERNANCE-19, TEAMS-18; added none.

## Round 1 — Remove unreachable inline ballot

GOVERNANCE-19: removed the details page's impossible repeated CanCastBallot
branch and the inline-only form layout. AssemblyBallotFormModel no longer
carries a layout flag; the live assembly-flow caller retains the same heading,
spacing, hidden Flow field and submit button. Removed the two unused resource
keys from all seven cultures. No controller, authorization, audit, GDPR, schema,
navigation or visible layout behavior changes; Governance's invariants stay true.

Discovery covered Governance's conditional ballot rendering, every form-model
constructor, the shared partial and resource-key consumers across src/tests.
No compatible sibling was excluded. The posted form's Flow flag remains live
in controller routing and is outside this dead-layout correction.

Validation: 588 Governance tests and 44 resource-parity tests passed; ledger
YAML parsing, diff review and suppression checks passed. Integration tests
were not run.
Commit: refactor(governance): remove unreachable ballot layout (GOVERNANCE-19).

Pre-approved contract changes: none (the form model is internal, D2).
Needs Peter: no new proposals.
Hygiene: none. Substantive fixes: 3. One rung-14 commit; one rejected batch (round 3).

Deferred: CENTRAL-114 still has TicketCheckoutOrder and its siblings in Tickets;
Peter's January TicketTailor retirement condition remains. TEAMS-18 is closed
in round 2. Its access-matrix correction is distinct from round 1's dead ballot
layout, not a split of compatible instances.

Discovery section: not reached (ledger work).
Removal section: not reached (ledger work).

## Round 2 — Correct Teams role-management access

TEAMS-18: the Teams help dialog now shows role management as denied to Teams
Admins, and the Assistant's preload no longer lists it as their capability.
The shared contribution now matches RoleService.CanManageAsync and Roles-5:
only Admin, Roles Admin or an owner's coordinator may manage named roles.
Authorization itself is unchanged. Teams' negative-access doc now states the
boundary explicitly; the existing matrix assertion was corrected, not expanded.

Discovery covered Teams' role-management claims, Roles' authorization and card,
and both shared consumers. One matrix cell was wrong. CanManageRoles in the
members page controls membership additions/removals, not named roles, so it is
not a sibling correction. No compatible candidate was excluded or split.
The corrected existing matrix test failed before the production change.

Validation: 630 Teams tests, 3 Base access-matrix tests and 3 Agent preload
matrix tests passed. YAML parsing, diff and suppression checks passed.
Integration tests were not run.
Commit: fix(teams): correct role-management access matrix (TEAMS-18).

No new public contract, localization, schema, audit, GDPR or navigation changes.
The help dialog's existing English-only content exemption applies.

## Round 3 — Keep stream failure handling together

AnthropicClient.StreamAsync delegates exception logging and classification to
its existing helper, now named ReportFailure. The loop retains its original
catch filter, finalizer, usage accounting and enumerator disposal. ReportFailure
logs the same warning/error before returning the same public failure code.
This keeps the provider-failure decision in one place without adding a method,
type, contract or test. LLMs' existing invariants remain true.

Score: methodComplexity — move the failure-reporting decision out of the
stream event loop into the existing classifier.
StreamAsync: 71 points / CC 42 → 51 points / CC 33.
Classify → ReportFailure: no priced entry before or after.
Measured against parent edd99820a: total drop 15; verdict improved;
suspiciousImprovements empty. The named method's own complexity entry fell.
No nightly total is asserted here; the wrapper measures it.

Validation: all 96 LLMs tests passed after measurement; diff and suppression
checks passed. Integration tests were not run.
Commit: refactor(llms): centralize stream failure reporting.

Rejected and reverted: Finance.BookOneTransferAsync's three preparation-step
extractions lowered its entry 127 / CC 64 → 98 / CC 53, but reforge reported
regressed (+24 overall). Finance's source was restored exactly; no part of that
batch remains. Its rejected measurement is outside the checkout in the logs.

Discovery covered StreamAsync, the existing classifier and the token-counting
path. CountTokensAsync deliberately throws translated transport exceptions,
rather than emitting stream finalizers, so it is not the same correction.
No compatible instance was split. No behavior, authorization, schema, GDPR,
audit, localization or navigation change.

Inspected score candidates retained for later judgment: ProfileEmailsController
needs IUserManagement's internal external-login read through its builder;
ShiftManagerTool.ManageAsync binds action-specific fields in one MCP endpoint;
StartCheckoutAsync couples recipient validation to pricing and resale allocation;
StatementLedger.Build tracks opening/closing state while applying ordered entries;
TaxWorksheet.Build shares quarter-availability state across classifications;
UpdateTeamCoreAsync couples sensitivity authorization to tracked mutations;
MailerLiteImportService.ApplyAsync carries per-user/address deduplication and
outcome counters across its branches. No safe simplification was established
for these during this round; they were not edited.
