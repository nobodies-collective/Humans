# Debt sweep — 2026-12-28 00:00 UTC

## Ledger

Open rows **3 → 2** across 47 valid files. Closed STORE-12.

- CENTRAL-114 waits for TicketTailor retirement. TicketTailor still issues Campaigns discount codes.
- CONTAINERS-4 remains open. Camp and City Planning writes redirect on refusal, discarding the form state. Preserving selected photos needs a reviewed form flow shared by both screens.

## Completed work

- STORE-12 `f460d7be6`, `fdd4d21af`, `5a661add0`. Store order lines and payments fit phone width. On phones, camp leads open Details to remove a line. Euro units appear in the four money headers. The 390px demo assertion exercised Details and checked the payment totals. Independent look review rated the tables 4/5, and the rule re-check verified R54. Store tests passed (537).
- `97986ac83`. Rideshare keeps six route, date and seat helpers inside their callers' types. The six entries each fell from 2 to 0 (−12). Rideshare tests passed (241).
- `705636235`. Users reads through the existing `IUserService` at four call sites. `UsersAdminLegalNamesController` and `LegalNameService` each removed a 36-point write-capable dependency. Narrower read dependencies added 24 points (net −48). Users tests passed (1,064).
- `f3563786f`. Preapprovals keeps nine role and grant helpers inside their callers' types. The nine entries each fell from 2 to 0 (−18). Preapprovals tests passed (209).
- `1cb74c26b`. Store keeps eight pricing, order and invoice helpers inside their callers' types. The eight entries each fell from 2 to 0 (−16). Store tests passed (537).
- `4b7bb0e6e`. Surveys keeps nine rendering and survey helpers inside their callers' types. The nine entries each fell from 2 to 0 (−18). Surveys tests passed (704).
- `4e1505d67`. Grants keeps ten lookup and notice helpers inside their owning service. The ten entries each fell from 2 to 0 (−20). Grants tests passed (108).
- `9cac6a47e`. Removed a Didit test and fixture hook that only exercised `HttpClient` cancellation. Didit tests passed (19).
- `383b4611b`. Removed the unused DemoData `BillOf` and `ProductOf` lookups. A tracked-file search found only their declarations, and DemoData built.

## Score pass

The six-batch limit ended the pass with 132 points removed against a 213-point target. The queue examined 295 candidates (44 accepted, 1 rejected, 250 skipped), with 1,066 remaining. Guide's three-pass rewrite raised the score by one point (complexity −8, method count +9), so the change was reverted.

## Discovery

Discovery section: Cantina.

Checked roster dates and arrival days, dietary save and decline, role checks, audited disclosure and CSV, export and erasure. No reproducible defect surfaced. The member-facing localization checks kept the documented English-only Tour and operator-only controls. Section resource keys met the prefix rule. No Calendar or Tickets TODO/HACK compromises surfaced.

Both test name baselines are in nobodies-collective/Humans#1570. Issue triage checked seven open candidates (search limit 100 per label). The refund issue nobodies-collective/Humans#1680 overlaps the payments PR nobodies-collective/Humans#1678. The argument-binding issue nobodies-collective/Humans#1683 and the multi-screen issues remain for separately scoped fixes.

Removal section: CityPlanning, after wrapping through the section inventory.

## Coverage

The existing Store demo supplied the order and payment states. The view uses existing localized labels, with euro units in every culture. The other changes narrow internal dependencies, remove unused fixture code or remove a test pin. The scope checks applied to localization, visual review, demo data and tests.

Stop: six Reforge batches reached. Discovery and removal checks complete.
