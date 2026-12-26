# Debt sweep — 2026-12-26 00:17 UTC

## Ledger

Open rows: 5 → 2. Closed CENTRAL-128, CITY-12 and CITY-13. Added none. Both explicit null inboxes were read as empty. CENTRAL-114 and CONTAINERS-4 remain intact because their `standard` review tier is unrecognized by the inbox policy. CENTRAL-114 also awaits TicketTailor retirement.

## Fixes

- `6dd0e66cb` aligns the cross-section and City Planning docs with event-scoped container routes, ownership, and authorization. Ledger YAML and doc claims checked against source.
- `0afd821d1` removes the unused City Planning test enum. All 221 City Planning tests passed.
- `0ad727e97` removes repeated Campaigns wave-recipient lookups and the intermediate ID list. The code count gate, grant order, email and per-recipient audit remain in place. All 131 Campaigns tests passed.

Discovery section: Campaigns.
Removal section: CityPlanning, with a whole-source unused-member pass.

## Remaining work

The Reforge hotspots inspected include Financial booking and report stages, Checkout fulfillment, MCP action dispatch, Teams mutation authorization, MailerLite deduplication, and the analyzer's first diagnostic location. None had a safe candidate for this run. No actionable display-sort rows or Calendar/Tickets TODO or HACK markers surfaced. Standalone test-name work was outside the production-first policy.

No pre-approved contract changes or new maintainer decisions. Validation exceptions are listed above. This run continued through its valid ledger rows and discovery.
