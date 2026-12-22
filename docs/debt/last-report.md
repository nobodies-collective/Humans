# Debt sweep — 2026-12-22

Ledger: 5 → 4 open rows. Closed CAMPAIGNS-6; added none.

## Round 1 — Campaigns

Removed the unused redemption write contract, DTO, registration, service forwarding
method and repository implementation. Repository-wide consumer search found only
that chain and its tests. Removed the retired implementation's tests and updated
contract documentation. Existing stored redemption dates and their read/export
paths remain intact. One substantive fix; no hygiene-only closures.

Validation: Campaigns tests (128 passed), Web architecture tests (45 passed), YAML parsing,
no remaining references to the removed symbols, and diff checks.
Commit: `debt(campaigns): remove unused redemption writes (CAMPAIGNS-6)`.

Pre-approved contract changes: none added. Removed unused `ICampaignWrite` and
`DiscountCodeRedemption` under the hard rule permitting cross-section writes only
when another section needs them.

Needs Peter: none identified this round.

Deferred: CENTRAL-114 retains Peter's January retirement condition; both
`TicketOrder` and `TicketCheckoutOrder` still exist. TASKS-1–3 remain for later
rounds. No related Campaigns candidates were split. No rung-14 work or reverts.

Discovery section: not reached
Removal section: not reached (ledger work only)
