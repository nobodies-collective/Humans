<!-- freshness:triggers
  src/Sections/Humans.Roles/Controllers/**
  src/Sections/Humans.Roles/Services/**
  src/Sections/Humans.Roles/Authorization/**
  src/Sections/Humans.Roles/Mcp/**
  src/Sections/Humans.Roles/Section.cs
-->

# Roles — Authorization

| Controller | Scope | Roles | Source |
|---|---|---|---|
| `RolesController` (`/Roles`) | Class | `[Authorize]` (authenticated) | — |
| `RolesController.Index` / `Role` | Action | (authenticated via the class) | Lists only the roles `GetVisibleRolesAsync` shows the viewer: private roles and hidden owners' roles need manage rights or Admin, RolesAdmin or Board |
| `RolesController.Admin` (`/Roles/Admin`) | Action | `RolesAdmin, Board, Admin` | `RolesPolicies.Read` (read-only) |
| `RolesController.Owner` / `Add` / `Edit` / `Delete` | In-method | Admin, RolesAdmin, or a coordinator of the owner or an ancestor, else `Forbid()` | `IRoleManagementService.CanManageAsync`; the service re-checks on every write |
| `RolesController.Assign` / `Unassign` | In-method | As above; a coordinator role's holders change only for Admin and RolesAdmin | `IRoleManagementService.CanManageAsync` in the service |
| `RolesController.StepDown` | In-method | The team role's holders, for themselves, else `Forbid()`; `NotFound()` for a camp's role | The service reads the caller and checks they hold the role |
| `RolesController.LeavingNote` | In-method | Who steps down, the role's other holders, and whoever manages the owner's roles, else `NotFound()` | `IRoleStepDownService.GetStepDownsAsync`. The suggestion shows only to its author and to whoever can fill the role |
| `RolesController.SaveNote` / `KeepRole` / `DeclineTalk` | In-method | Who steps down | `IRoleStepDownService` |
| `RolesController.CompleteStepDown` | In-method | Who steps down; another holder once the note is finished; whoever can fill the role | `IRoleStepDownService` |

Every POST carries `[ValidateAntiForgeryToken]`.

## MCP

`RolesManagerPolicy` uses `RolesManagerHandler` for `RolesManagerRequirement` in [the policy source](../Authorization/RolesManagerPolicy.cs). Discovery requires a user id and at least one managed owner. The target checks below still apply.

| Tool | Discovery | Per-call checks |
|---|---|---|
| `roles` | Authenticated | `GetVisibleRolesAsync` excludes inactive owners. Private roles and hidden owners require owner management or Admin/RolesAdmin/Board. Hours require `CanManageAsync`, matching the browser edit form. |
| `role_manage` | The `RolesManager` policy requires `GetManagedOwnersAsync` to find at least one active owner | Target owner management, then service create/update authorization and validation. Coordinator-role edits require Admin/RolesAdmin. |

Only planning add/edit is exposed. Permission keys, coordinator status and holders cannot be changed through MCP. Holder results contain burner name, id and slot only.