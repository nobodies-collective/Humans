# Debt sweep — 2026-12-24

Ledger: 3 → 2 open rows. Closed GOVERNANCE-19; added none.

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
Hygiene: none. Substantive fixes: 1. No rung-14 work or reverted batches.

Deferred: CENTRAL-114 still has TicketCheckoutOrder and its siblings in Tickets;
Peter's January TicketTailor retirement condition remains. TEAMS-18 is confirmed
by Teams' access matrix and Roles' CanManageAsync; it is a distinct content
correction for a later round, not a split of this ballot-layout batch.

Discovery section: not reached (ledger work).
Removal section: not reached (ledger work).
