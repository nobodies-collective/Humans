# Daily tech-debt sweep — 2027-01-02

## Ledger

Open rows **2 → 2** across 47 valid files.

- **CENTRAL-114** remains open. TicketTailor still serves campaign codes, and the historical `TicketOrder` still has consumers. The checkout rename follows retirement of that code.
- **BUDGET-19** remains open. All three views still use inline editors. The required independent screen review uses a reviewer outside this nightly run's helper set.

## Score batches

- f40057528: eight same-type helpers made private (Budget, HiEvents, Onboarding, Pretix, Tasks). Each entry 2 → 0, total −16. 1151 scoped tests passed, including 37 Web architecture tests.
- 3839b0f26: Teams member access merge, BuildClaim CC 30 → 15 and score 44 → 17, total −18. 634 Teams tests passed.
- 24f2ffa06: Finance tax worksheet keeps monthly VAT evidence separate from quarter totals, Build CC 48 → 21 and score 85 → 27, total −32. 886 Finance tests passed.
- 72cbbd39f: Razor markup analyzer separates attribute-value scanning from tag parsing, ReadAttributes CC 32 → 19 and score 49 → 23, total −17. 374 analyzer tests and 37 Web architecture tests passed.
- 2b1a5d28e: Google Drive inventory combines one completed result per drive, ReadDrivesAsync CC 56 → 14 and score 106 → 15, total −52. 858 Google tests passed.
- b7cd91d53: ten later-queue helpers made private (Agent, Calendar, Containers, Governance, Holded, Pleo, Shifts, Stripe). Each entry 2 → 0, total −20. 3,295 scoped tests passed, including 37 Web architecture tests.

The six batches removed 155 points against a 217-point target. The queue examined 181 entries: 22 accepted, 5 rejected, 154 skipped and 1,107 pending. The skip count includes 132 previous dispositions matched to the identical source tree at the start of this run.

Reverted below the ten-point gate:

- Guide candidate 137 reverted. Reforge measured CC 26 → 2 for Rewrite, but only −2 in total against the ten-point gate.
- MailerLite candidates 142 and 280 reverted. ApplyAsync CC 42 → 37 and BuildPlanAsync CC 20 → 17, total −7.
- Tasks candidate 788 reverted. CheckDependencies CC 27 → 16, total −8.
- Surveys candidate 403 reverted. SendDueRemindersAsync CC 26 → 17, total −4.

## Discovery

Discovery section: Cron.

- Reviewed scheduling, run history, manual starts and their authorization. No reproducible defect surfaced.
- The localization pass found operator-only messages in the reviewed routes. The neutral resource scan found no keys outside the allowed prefixes. No tracked section TODO/HACK sites, linked root rows or test naming baselines surfaced. The cancellation cases reviewed covered sync, timeout reporting or writes.
- Issue triage returned two items with a 100-result limit per label. nobodies-collective/Humans#1732 has an open issue-drain PR. nobodies-collective/Humans#1434 tracks the remaining demo states separately.
- 3c0c8b59a: Teams uses one post-authorization feature check across the five early-entry admin routes and removes 17 lines. 634 Teams tests passed.

Removal section: Teams.

Seven substantive commits from `aa25a13cba52a0471ebbbc84fba082c04cb5dc4b`. Work through discovery took 47 minutes. Final solution validation and the final Reforge comparison are recorded in the PR.

Stop: six Reforge batches reached. Discovery and removal checks complete.
