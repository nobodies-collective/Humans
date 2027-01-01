# Daily tech-debt sweep — 2027-01-01

## Ledger

Open rows **2 → 2** across 47 valid files. Every file and row validated.

- **CENTRAL-114** remains open. TicketTailor still serves campaign codes, and Tickets still reads the historical `TicketOrder` for reporting and export. The checkout renames wait for that code to retire.
- **BUDGET-19** remains open. Budget uses inline forms on the three cited screens. The required panel and screenshot reviewer models are outside this run's native helper set.

## Score batches

- Cron, Debug, Development, Events and Pleo (`b0e1a4ae0`), `internalWiderThanUse`. Eight helpers became private to their declaring types. Each entry fell from 2 to 0, for −16 total. 790 section tests and 37 Web architecture tests passed.
- Calendar (`06b2708ed`), `methodComplexity`. Track each banner slot's last occupied day instead of its full history. `BuildWeekLayout` CC 23 → 14, entry 30 → 15, net −16. 429 Calendar tests passed. 247,335 input sequences matched the previous assignments.
- Workgroups (`d18ec5ab5`), `methodComplexity`. Keep Board and coordinator meter construction in separate steps of the same contributor. `GetMetersAsync` CC 25 → 7, entry 34 → 7, net −12. 510 Workgroups tests passed.
- Roles (`656eb31ea`), `methodComplexity`. Group scheduling and permission checks while preserving which refusal wins. `InputRefusal` CC 34 → 13, entry 53 → 14, net −10. 151 Roles tests passed.
- Finance (`607191b9f`), `methodComplexity`. Build the row hierarchy from completed spending leaves. `SpendingTree.Build` CC 56 → 41, entry 106 → 69, net −19. 886 Finance tests passed.
- Analyzers (`98ba6d141`), `methodComplexity`. Find the first DbContext reference before resolving its location, so all matched symbols use one location check. `FindFirstDbContextReference` CC 38 → 2, entry 62 → 2, net −43. 374 analyzer tests and 37 Web architecture tests passed.

The six batches reduced the start score by 116 points against a 218-point target. The queue examined 145 candidates, with 13 accepted entries, 2 rejected, 130 skipped and 1,155 pending at the six-batch cap.

Two measured candidates were reverted below the ten-point gate. Permissions `BuildOwnersAsync` saved six points and Rideshare `ExpressInterestAsync` saved three.

## Discovery

Discovery section: Containers.

- City Planning (`b5bd8b315)) limits the overview response to placed IDs, names and shapes. Map admins and leads with placement access receive the planner inventory. The overview regression failed on the previous code, then all 220 City Planning tests passed.
- The resource-key scan found no keys outside the allowed prefixes. The literal text checks surfaced operator views and Tour's documented English copy. There are no tracked naming baselines or TODO/HACK sites in section sources. The reviewed cancellation and dispatcher cases exercise distinct sync or write paths.
- Issue triage returned two items with a 100-result limit per label. nobodies-collective/Humans#1732 has an open issue-drain PR. nobodies-collective/Humans#1434 tracks the remaining demo states separately.
- Preapprovals (`bc6fe89d7`) removes the unused in-app notice failure flag. Deadline reminders continue to require successful email before the sent marker is written. All 211 Preapprovals tests passed.

Removal section: Preapprovals, following an inventory of private method references and obsolete declarations.

Eight substantive commits against `77f171d9ebf19c3d9a9af35df2c2e34df959fb6f`. Work through discovery took 37 minutes. Final solution validation and the final Reforge comparison are recorded in the PR.

Stop: six Reforge batches reached. Discovery and removal checks complete.
