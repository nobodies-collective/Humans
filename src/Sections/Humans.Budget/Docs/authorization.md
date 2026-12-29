# Budget — Authorization

| Controller | Scope | Roles | Source |
|---|---|---|---|
| `BudgetController` | Class | `[Authorize]` (authenticated) | — |
| `BudgetController` runtime guards | In-method | `authService.AuthorizeAsync(User, FinancePolicies.Manage)` and `authService.AuthorizeAsync(User, category, BudgetOperationRequirement.View)` / `Edit` | Resource-based (see handler below) |
| `BudgetAdminController` (`[Route("Budget/Admin")]`) | Class | `FinanceAdmin, Board, Admin` to read; every POST `FinanceAdmin, Admin` | `FinancePolicies.Read` on the class, `FinancePolicies.Manage` on every POST (years, groups, categories, line items, projection, ticket sales sync). The pages show edit controls only to `FinanceAdmin, Admin` |

## Resource-Based Authorization Handler

| Handler | Requirement | Resource | Path |
|---|---|---|---|
| `BudgetAuthorizationHandler` | `BudgetOperationRequirement` (`View`, `Edit`) | `BudgetCategorySnapshot` | `Authorization/BudgetAuthorizationHandler.cs` (registered in `Section.cs`) |

Finance Admin and Admin may view every category. Anyone else must hold Edit budget on at least one department and cannot view restricted or ticketing categories; other departments' categories and archived years are allowed. Edit needs Edit budget on the category’s team or a department above it. Nobody, Finance Admin included, edits in a closed or archived year. The controller authorizes View before loading active team options.
