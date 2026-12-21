<!-- freshness:triggers
  src/Sections/Humans.Tasks/Controllers/**
  src/Sections/Humans.Tasks/Authorization/**
  src/Sections/Humans.Tasks/Mcp/**
  src/Sections/Humans.Tasks/Services/TaskService.cs
  src/Humans.Web/Filters/AccessDeniedExceptionFilter.cs
  src/Sections/Humans.Tasks/Section.cs
-->

# Tasks — Authorization

| Controller | Scope | Roles | Source |
|---|---|---|---|
| `TasksAdminController` (`/Tasks/Admin`) | Class | `TasksAdmin, Board, Admin` | `TasksPolicies.Read` |
| `TasksController` (`/Tasks`) | Class | `[Authorize]` (authenticated) | — |
| `TasksController.Index` / `Open` / `Timeline` / `Team` / `Details` | In-method | Hidden tasks and hidden teams' pages filtered by `TasksAccess.CanSee` / `CanSeeTeam`; a task or team the viewer cannot see is a 404 | `TasksAccess` |
| `TasksController.Add` / `Edit` / `Assign` / `Unassign` / `AddDependency` / `RemoveDependency` / `Approve` / `Decline` / `Delete` | Service | The controller only checks the task is visible (404 otherwise). `TaskService` requires `Tasks.Manage` on the task's team (both teams to move) and throws `AccessDeniedException`, which `AccessDeniedExceptionFilter` turns into 403. `Add` also returns `Forbid()` when the form's team differs from the route's. `TasksAccess` only picks buttons | `TaskService` |
| `TasksController.SetStatus` | Service | A manager sets any status; a person confirmed on the task sets any but cancelled; otherwise `TaskService` throws `AccessDeniedException`, answered with 403 | `TaskService` |
| `TasksController.Claim` / `Release` / `Withdraw` | In-method | Any authenticated viewer who can see the task; the service enforces slot and state rules | `TasksAccess.CanSee` |
| `TasksTool` (`tasks`, one task with `id`) | Class | `[Authorize]`: every member; same visibility as the pages, a task or team the caller cannot see is "No such task." / "No such team." | `TasksAccess.CanSee` / `CanSeeTeam` |
| `TaskMemberTool` (`task_mine`: claim, release, withdraw, status) | Class | `[Authorize]`: every member, on a task they can see; `TaskService` refuses a status the caller may not set | `TaskService` |
| `TaskManagerTool` (`task_manage`: add, edit, delete, assign, unassign, wait_add, wait_remove, approve, decline) | Class | `[Authorize(Policy = TasksManagerPolicy.Name)]`: holds `Tasks.Manage` on some team, so only managers see the tool. Each action goes to `TaskService`, which requires `Tasks.Manage` on the task's team (both to move). A refusal is an access-denied protocol error from `McpToolScopeGate` | `TasksManagerPolicy`, `TaskService` |

Every POST carries `[ValidateAntiForgeryToken]`.

## Permissions

| Permission | Check | Resource | Who holds it |
|---|---|---|---|
| `Tasks.Manage` | `IPermissionService.GetOwnersAsync` in `ITaskService.GetAccessAsync` | Team `Owner`, sub-teams included | Admin, TasksAdmin everywhere; holders on the team or a parent team |

`TasksManagerPolicy` (internal, registered in `Section.AddPolicies` with `TasksManagerHandler`) admits anyone whose `IPermissionService.GetOwnersAsync(Tasks.Manage)` holds a team owner, which is what `ITaskService.GetAccessAsync` asks. It decides who sees the `task_manage` MCP tool only (`tasks` and `task_mine` are `[Authorize]` for every member); it grants nothing the per-team checks do not.

`TasksAccess`, built by `TaskService.GetAccessAsync`, also records whether the viewer holds one of `TasksAccess.SeesAllRoles` (TasksAdmin, Board, Admin: the roles `TasksPolicies.Read` requires; sees every task, hidden ones included; grants no write) and whether the account is active (claiming needs it).
