# Debt sweep — 2026-12-29 00:00 UTC

## Ledger

Open rows **3 → 2** across 47 valid files.

- GOVERNANCE-20 moved to [nobodies-collective/Humans#1699](https://github.com/nobodies-collective/Humans/issues/1699) for a dedicated Board vote note migration that requires approval.
- CONTAINERS-4 moved to [nobodies-collective/Humans#1700](https://github.com/nobodies-collective/Humans/issues/1700) for shared form recovery on the Camp and City Planning pages.
- CENTRAL-114 waits for TicketTailor retirement. Both ticket-order names are still in use.
- Added CITYPLANNING-14. The history panel shows stored English save and restore notes to members using translated pages. Localizing these notes requires preserving the distinction between generated actions and authored text.

## Completed work

- Shifts commit `9aca19bb0`. Use shared visible event-shift query and inclusive dates. Coverage method CC 35 → 20, methodComplexity 55 → 25, net −33. 1,176 section tests passed.
- Holded commit `7db1e7335`. Five local helpers private; each access-width entry 2 → 0, net −10. 389 tests passed.
- Users commit `df0045a5f`. Separate public bio and admin contacts in PersonSearchMatcher. Match CC 37 → 13, with CC 10 and 4 in the extracted phases. Named rule −31, net −33. 1,064 tests passed.
- Containers commit `f7bf4c2c6`. Share coordinate bounds and separate ring validation. Envelope CC 24 → 7, ring CC 7. Named rule and net −18. 134 tests passed.
- Events commit `d99a681c4`. Split CSV text and recurrence checks. ValidateRows CC 32 → 7, content and recurrence CC 6 each. Named rule −30, net −23. 575 tests passed.
- Shifts commit `3e0a1489f`. Copy each rota with its valid shifts. CopyEventRotasAsync CC 27 → 19, CopyRota CC 4. Named rule −11, net −10. 1,176 tests passed.
- Hi.Events and Pretix commit `6af8fe596`. Removed two vendor tests and their fixture hooks that repeated shared HttpClient cancellation coverage. Both section suites passed.
- CityPlanning and Google commit `0dea3eff9`. Removed two private single-value wrappers. CityPlanning passed 220 tests and Google passed 853.

## Score pass

Six scored batches removed 127 points against the 215-point target. The queue examined 113 entries (10 accepted, 3 rejected, 100 skipped), with 1,207 pending.

- Users email-controller dependency change scored −23 with a `traded` verdict and was reverted.
- The Permissions index extraction saved eight points and the Roles validation extraction saved seven, both below the ten-point gate. The first Shifts coverage extraction saved five points. Reusing the existing query brought the revised batch to 33 points.

## Discovery

Discovery section: CityPlanning.

Reviewed map access and history, event settings and schedule, container writes, and placement geometry. The notes finding is in the ledger. The two test-name baselines are covered by open nobodies-collective/Humans#1570. Default section resource sets follow the prefix rules. Calendar and Tickets had no TODO/HACK results. Literal notices reviewed on operator pages and the Tour followed their documented audience rules.

Issue triage returned two open candidates with a limit of 100 results per label. The remaining work on nobodies-collective/Humans#1434 needs scoped demo scenarios. The remaining work on nobodies-collective/Humans#1667 needs structured audit details for the member-facing Calendar and Store views.

Removal section: CityPlanning, after wrapping through the section inventory.

The section tests covered filtering and rota copies, public and private search cases, placement errors and audit, imports, and the two private wrappers. The changes use existing contracts and sections' existing data.

Scoped work and discovery took 48 minutes.

Stop: six Reforge batches reached. Discovery and removal checks complete.
