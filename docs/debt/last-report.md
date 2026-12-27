# Debt sweep — 2026-12-27 00:00 UTC

## Ledger

Open rows **2 → 2** across 47 valid files. No rows closed or added.

- CENTRAL-114 remains open. TicketTailor still builds, and the rename is scheduled for its retirement.
- CONTAINERS-4 remains open. Both the camp and City Planning create/edit forms discard validation state on failure. The shared fields render stored values. Keeping selected photos requires retaining the form in the browser, and returning a full page on a failed write would require rebuilding and authorizing each page separately.

## Completed work

- `2b029c448` records GitHub document sync failures once and preserves warning and error severity. All 355 Consent tests passed.
- `686a6a029` shares the localized error response for event CSV parse failures. All 559 Events tests passed.
- `ab081eafa` shares public wizard lookup and eligibility checks before both rendering and submitting a survey page. All 706 Surveys tests passed.

Discovery section: Camps.

Removal section: CityPlanning, after wrapping through the section inventory.

## Rejected candidates

Checkout platform-state extraction reduced `ApplyStatusAsync` from CC 43 to CC 37, but raised Reforge's total by 2 points. The change was reverted. Other reviewed hotspots involved accounting sequences, the published shift tool shape, team mutation rules, MailerLite consent reconciliation, or analyzer diagnostic order. The candidates offered no safe reduction.

Existing PRs cover the Guide placeholders, name-card hover, Google group links, erased-account work, and related Budget changes. The remaining demo review states span work already in progress. Test name baselines were left to their own cleanup.

No contract changes. The remaining ledger work needs TicketTailor retirement or a reviewed form design.
