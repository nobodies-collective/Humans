# Containers — Data Access

## Containers

Folders: `src/Sections/Humans.Containers/Services/` (`Service`) and
`src/Sections/Humans.Containers/Data/` (`Repository`). **DbContext:**
`ContainersDbContext`, reached only by `Repository`
(`src/Sections/Humans.Containers/Data/Repository.cs`, implements
`IContainerRepository`).

### Service (Scoped, registered as `IContainerService`)

Repository: `IContainerRepository`.

| Table | R/W |
|-------|-----|
| Containers | R/W |
| ContainerImages | R/W |
| ContainerPlacements | R/W |

Cross-section calls via `ICampService`, `ITeamService`, `ISettingsService`, `IAuditLogService`,
`IFileStorage`, and `ContainersCaller` for access. No cache.

### ContainersCaller (Scoped)

No repository. Decides who may do what from `ICurrentUserContext`, `IUserService`,
`ISystemRoleService`, `ICampService` (who leads a camp at an event), `ICityPlanningService`
(team membership, placement switch) and `ISettingsService` (the active event).

### EventIdsHandover

Start-up SQL that gives old placements their event. It reads Settings' `settings_events`, the one
place this section touches another's table, under the handover exception.

