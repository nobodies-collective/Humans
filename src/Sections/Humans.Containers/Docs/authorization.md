# Containers — Authorization

| Controller | Scope | Roles | Source |
|---|---|---|---|
| `ContainerController` | Class | `[Authorize]` (authenticated) | — |
| `InventoryController` | Class | `CityPlanningMapAdmin` | Admin, Camps Admin or City Planning team. Inventory writes repeat this check in the service. |
| `Service` writes | In-service | `ContainersCaller.RequireAsync(campId, eventId, ContainerOperation.{Manage, Place})`; throws `AccessDeniedException` (Forbid) | Same rules as the handler below |
| `Service.GetOwnersAsync` | In-service | `ContainersCaller.RequireAsync` with no camp, so only Admin, Camps Admin or the City Planning team | The owner list for the inventory editor |
| `Service.ExportPlacementsAsGeoJsonAsync` | In-service | `ContainersCaller.SeesEveryCampAsync` for every camp, otherwise `GetLeadCampIdsAsync` | A caller who leads no camp at the event gets nothing |
| Other `Service` reads | None | — | The calling page or endpoint decides what to show |
| `ContainerController` index page | In-method | `authorizationService.AuthorizeAsync(User, target, ContainerOperationRequirement.{Manage, Place})` | Resource-based (see handler below) |

## Resource-Based Authorization Handler

| Handler | Requirement | Resource | Path |
|---|---|---|---|
| `ContainerAuthorizationHandler` | `ContainerOperationRequirement` (`Manage`, `Place`) | `ContainerAuthorizationTarget` | `Authorization/ContainerAuthorizationHandler.cs` (registered in the section's own `Section.cs` DI) |
