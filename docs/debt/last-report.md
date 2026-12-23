# Debt sweep — 2026-12-23

Ledger: 10 → 9 open rows. Closed CAL-9; added none.

## Round 1 — Calendar owner selection

CAL-9: the shared create/edit selector now retains an unavailable owner as a
selected option, using the existing translated instruction to choose an active
team. Editing an unrelated field no longer silently assigns the first eligible
team. Existing service validation still refuses inactive or hidden owners.
The section invariant now describes the required explicit choice.

Discovery covered the selector, its create/edit consumers, and validation
redisplays. No compatible sibling correction was excluded or split.
A rendered Razor regression failed before the production fix and covers eligible
and unavailable owners, including submitted ModelState. Read-only review accepted.

Validation: Calendar tests, ledger YAML parsing, diff and suppression checks.
Commit: `fix(calendar): preserve unavailable event owners (CAL-9)`.

Pre-approved contract changes: none.
Needs Peter: none newly identified.
Hygiene: none. Substantive fixes: 1. No rung-14 work or reverts.

Deferred: CENTRAL-114 retains Peter's January retirement condition;
TicketOrder and TicketCheckoutOrder still exist. Remaining Calendar rows await
later rounds; they are distinct corrections, not split selector instances.

Discovery section: not reached (ledger work).
Removal section: not reached (ledger work).
