# Budget: target shape

Written fresh by each section-doctor run, before it scans anything. History at the bottom.

## What the section does

Holds the association's plan for a year's money: what it expects to earn, what each department may
spend, and on what. Finance Admin builds the plan and sets the amounts; departments fill in the
lines of their own part; everyone signed in sees a summary. Income and fees from real ticket sales
replace the expected ones every night, and the weeks still to come are worked out again from them.
Changes are kept in the history for as long as Audit keeps entries, and Board can read it too.

## The shapes

| Question | Surface |
|---|---|
| Where does the money go? | `/Budget/Summary` |
| What does the plan look like for my department? | `/Budget`, `/Budget/Category/{id}` |
| Change a line of my department | `/Budget/LineItems/*` |
| What does the whole plan look like? | `/Budget/Admin`, `/Budget/Admin/Years/{id}`, `/Budget/Admin/Categories/{id}` |
| Build the plan: years, groups, categories, lines | `/Budget/Admin/Years`, and the forms on the pages above |
| Bring ticket sales in, set what is still expected | the sync and projection forms on the year page; the `budget-ticketing-sync` job |
| Who changed what? | `/Budget/Admin/Changes/{yearId?}` |
| Reads by Expenses, Finance, Store and Backdoor | `IBudgetService` |

## Structure

- Two thin controllers, one for departments and one for admins. They parse, call
  `IBudgetManagement`, and answer with a page or a redirect and a message. They decide nothing
  about money or access.
- One `BudgetService`: who may do what, which amounts are refused, the summary, the year's label from its
  event, and the history entries after each save.
- One `TicketingBudgetService`: turns a year's paid orders into weeks and hands them to
  `IBudgetManagement`. It holds no data.
- One `BudgetRepository`: each change is one method and one save.
- One way of cutting the season into weeks, `TicketingProjection.CalculateWeeks`, for the stored
  lines. The year page shows a preview while you type, from a JavaScript copy of the same rule.
- One result type for a save that can be refused. Saving the projection has its own, because it also
  returns how many lines it wrote.
- `Contracts/` carries only what other sections call.

## Invariants

- At most one year is Active; making one active closes the other
  (`BudgetRepository.UpdateYearStatusAsync`).
- Archiving closes a year for good (`BudgetRepository.UpdateYearStatusAsync`), and an active year can't be
  archived (`BudgetRepository.ArchiveYearAsync`).
- Nothing inside a closed year changes (`BudgetRepository.EnsureYearNotClosedAsync`). Finance Admin
  can make the year active again.
- By hand, only Finance Admin and Admin change years, groups, categories and the projection
  (`BudgetService.RequireFinanceAdminAsync`).
- Someone with Edit budget changes lines only in their own department's categories, never in a
  restricted or ticketing group, and nobody changes lines in a closed or archived year
  (`BudgetService.CanAsync`).
- Someone with Edit budget sees every department's categories, but not those of a restricted or
  ticketing group (`BudgetService.CanAsync`).
- An amount with more than two decimals is refused, not rounded (`BudgetService.ValidateMoneyAmount`).
- The ticket sales sync removes only the lines it wrote for expected weeks
  (`BudgetRepository.RemoveProjectedItems`), and sets a week whose orders are all gone to zero
  (`BudgetRepository.ZeroDroppedActualWeeks`).
- Ticket income counts only orders of the year's own event; a year without one, or whose event has
  no orders, is left alone (`TicketingBudgetService.SyncActualsAsync`).
- Cashflow-only lines count toward neither income nor spending
  (`BudgetService.ComputeBudgetSummary`).
- Every saved change is written to the history (`BudgetService.AuditAsync`).

## Seams

- Cashflow-only lines: stored, shown and left out of the totals, but no screen marks a line so.

## Deliberately not done

- No caching: few people use it.
- No links to other sections' data. Team, person and event names are asked for when a page is built.
- No own history table. Audit keeps the history.
- No name or number of its own for a year. It uses its event's.
- No paging of the history, which shows the newest entries only.

## Load-bearing weirdness

- **Expected weeks are written in the repository**, not the service, so they use the figures the
  same sync has just updated from real sales.
- **Ticket counts live in the notes of the lines** (`BudgetService.GetActualTicketsSold` reads them
  back). There is no other store of them.
- **Lines written by the sync are found again by their exact English text**
  (`BudgetRepository.UpsertTicketingLineItem`), whatever language the person syncing uses.
- **The two ticketing categories are found by name**, `Ticket Revenue` and `Processing Fees`.
  Renaming one stops the sync from finding it.
- **Stripe fees come as up to three lines a week**, by the VAT they carry; a fee whose VAT is unknown
  is taken as 21%, as is the ticket platform's fee.
- **History is written after the save**, so a failed entry never undoes a change.

## History

| Run | Date | Headline | PR |
|---|---|---|---|
| section-doctor | 2026-08-30 | First pass: doc truth, one home for the VAT math, untested invariants pinned | peterdrier/Humans#1565 |
| section-doctor | 2026-10-08 | Docs match the code; dead projection and GDPR plumbing gone | peterdrier/Humans#1936 |
| section-doctor | 2026-12-29 | "All Years" shows all years; group and summary totals add up; Board no longer sees empty edit boxes | nobodies-collective/Humans#1703 |
