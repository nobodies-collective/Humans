# Budget — Data Access

## Budget

Project: `src/Sections/Humans.Budget` — services under `Services/`,
repository under `Data/`. **DbContext:** `BudgetDbContext`.
`BudgetRepository` injects `IDbContextFactory<BudgetDbContext>` directly.
Owns `BudgetYears`, `BudgetGroups`, `BudgetCategories`, `BudgetLineItems`,
`TicketingProjections`.

### BudgetService (Scoped)

The only caller of `IBudgetRepository`, which reads and writes every table above.
Holds no personal data, so no `IUserDataContributor`. No `IMemoryCache`.
Cash flow (`/Finance/CashFlow`) is not Budget's: Finance's `CashFlowService`
computes it from `IBudgetService.GetActiveYearAsync`.

### TicketingBudgetService (Scoped)

No repository, no DB access of its own, no cache. The Tickets→Budget bridge:
reads paid ticket sales through `ITicketService.GetTicketOrdersAsync` (the
cached read surface), aggregates them into weekly ticketing actuals, and hands
those to `IBudgetManagement.SyncTicketingActualsAsync`, which owns every resulting
`BudgetLineItem` / `TicketingProjection` write.

The class is `internal` per HUM0034 and its contract
`ITicketingBudgetService` is a single-member internal interface — the test seam
for `TicketingBudgetSyncJob` in `Humans.Budget/Jobs/`; `BudgetAdminController`
deliberately injects the concrete class for its sync/projection actions.
Cron runs the job as `budget-ticketing-sync`, nightly at 04:35 UTC.
