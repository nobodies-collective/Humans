# Debt sweep — 2026-12-31 00:00 UTC

## Ledger

Open rows **6 → 2** across 47 valid files. Every file and row validated.

- Closed **BUDGET-17**, **BUDGET-18**, **CITYPLANNING-14**, and **EXPENSES-13**. No rows added.
- **CENTRAL-114** remains open. TicketTailor's `TicketOrder` and the current checkout order both have live callers. Peter deferred the rename until TicketTailor retires.
- **BUDGET-19** remains open. The two dialog variants passed Budget tests, but review found desktop dialog behavior on phones, then a separate admin-screen row-action problem. The forms stayed inline.

## Pre-approved contract changes

No public contract changes.

## Ledger work

- **BUDGET-17** (`f3db1b423`) uses the category access policy for the index, detail and edit entry points. 345 Budget tests passed.
- **BUDGET-18** (`feeb5de85`) names affected years, records and teams in Budget history. Projection-only and removal-only syncs remain visible, and no-op syncs leave no entry. 347 Budget tests passed and the audit panel approved the patch.
- **CITYPLANNING-14** (`0b7571907`) localizes new generated save and restore notes in all seven cultures. Authored and historical notes keep their stored wording. The CityPlanning context's EF-generated migration adds two nullable columns. 219 CityPlanning tests and the Web build passed. EF reported no pending model changes and the migration panel approved.
- Hygiene **EXPENSES-13** (`bf7112561`) corrected a stale project-reference comment. The reference serves `IBudgetService`. XML and ledger YAML validated.

## Score batches

- Surveys (`e6c6b1b6e`), `actionDispatcher`. Separate Back and Continue while sharing answer capture. The two `AdvanceWizardAsync` entries each fell from 30 to 0. Net −67. 704 Surveys tests and the DemoData build passed.
- Tickets (`0432243b7`), `actionDispatcher`. Separate the read-only preview and the confirmed CSV import. The two `BackfillFromCsvAsync` entries each fell from 29 to 0. Net −52. 839 Tickets tests passed.
- Cantina (`6bda94e3e`), `methodComplexity`. Share repeated CSV column writers. `Write` CC 29 → 2. Net −30. 107 Cantina tests passed.
- Consent (`198ee4f60`), `internalWiderThanUse`. Make `GetChainFollowIdsAsync`, `GetMissingVolunteerVersionIdsAsync`, `GetRequiredTeamIdsAsync`, `SyncDocumentAsync`, and `SyncSingleDocumentAsync` private to their declaring types. Each entry 2 → 0. Net −10. 353 Consent tests passed.
- Expenses (`31a031649`), `methodComplexity`. Group category lookups by the report's budget year, including the active-year group, and resolve account labels separately. `ResolveBookingLabelsAsync` CC 27 → 15, rule 38 → 17. Net −21. 698 Expenses tests passed.
- Camps, Finance and Issues (`c23e9c81d`), `internalWiderThanUse`. Narrow ten implementation helpers to their declaring types. Each entry 2 → 0. Net −20. Section suites passed with 624, 885 and 259 tests, respectively. All 37 Web architecture tests passed.
  - Camps: `CreateCampSeasonInfo`, `CreateCampEditData`, `CreateSeasonFromData`
  - Finance: `AccountRows`, `ExpenseMismatches`, `BookRows`
  - Issues: `DispatchCommentNotificationsAsync`, `DispatchStatusChangedNotificationAsync`, `ResolveSubmittedNotificationsAsync`, `DispatchAssignedNotificationAsync`

The six score batches saved 200 points against their own parents. At the end of the score pass, the run was 178 points below the starting score against a 218-point target. The queue examined 564 candidates, including 21 accepted entries, 9 rejected and 534 skipped. The six-batch cap left 757 pending.

Nine measured candidates were reverted below the ten-point gate. Guide HTML rewrite saved zero. MailerLite import, debug and audience sync saved eight, four and four. Anthropic streaming saved six. Store payment recording and invoice booking saved six and three. Expenses approval saved two and Survey reminders saved three.

## Discovery

Discovery section: Consent.

Reviewed consent signing, canonical version publication, active-member notices, reviewer permissions, accountable writes and user-data retention. The reviewed paths yielded no new ledger row.

- CityPlanning (`0e1177dee`) replaced five Spanish strings in the Dutch Barrio Map catalog with Dutch translations, covering the history title and area warnings. 219 CityPlanning tests and 43 Web resource parity tests passed.
- The resource-key prefix scan found no non-exempt keys. Calendar and Tickets had no TODO/HACK sites. The reviewed cancellation cases protect writes, error reporting or response disposal.
- Issue triage returned two results with a limit of 100 per label. nobodies-collective/Humans#1434 scopes the remaining demo states to separate scenarios. nobodies-collective/Humans#1732 needs the production Stripe movement category confirmed before classification.
- Teams test naming (`4594eba72`) cleared all 41 baseline entries and split a theory that selected between editing and removal. All 634 Teams tests passed with the naming analyzer active.
- Teams removal (`c73294742`) deleted the private `ResolveTeamPromptsAsync` helper. Its last caller was removed in nobodies-collective/Humans#1723. Deactivation resolves the pending requests directly. All 634 Teams tests passed again.

- Finance removal (`70f46a880`) dropped the unused argument of `FinanceCash.Row`. Each of its four callers used the default. The separate unread-row path still records its explanation. All 885 Finance tests passed.

Removal section: Finance, after a whole-inventory pass and a follow-up on the build diagnostics.

12 substantive commits plus two hygiene commits before this report. Work was validated against `origin/main` at `3abc67c2738db78afc3fc617fae5e13e4db3fa90`.

## Final validation

The solution build passed after regenerating the Web build outputs and setting `BaseOutputPath=bin/` on Linux. The standard suite passed with 18,305 tests across 64 projects and 3 skipped. The whitespace check passed.

Build and pragma counts were refreshed. ReSharper could not load `Microsoft.Bcl.AsyncInterfaces` 10.0.0.1, so its previous count was retained. Elapsed through local verification: 111 minutes.

Stop: six Reforge batches reached. Discovery and removal checks complete.
