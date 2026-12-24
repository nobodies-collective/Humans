# section-doctor — Containers — 2026-12-24

- Invocation: unattended, started by the maintenance dispatcher (cloud)
- Anchor commit: `df431696b` (origin/main at branch point); branch `section-doctor/2026-12-24T061151Z`.
- Budget: 2.5h.
- PR: pending

## Assessment summary

## Findings

## Debt verified

## Worked

## Skipped

## Retro

## Needs Peter

## File coverage

| Path | Disposition |
|---|---|
| `src/Sections/Humans.Containers/Authorization/ContainerAuthorizationHandler.cs` |  |
| `src/Sections/Humans.Containers/CallerBaseline.txt` |  |
| `src/Sections/Humans.Containers/ContainersAuditActions.cs` |  |
| `src/Sections/Humans.Containers/ContainersResource.ca.resx` |  |
| `src/Sections/Humans.Containers/ContainersResource.cs` |  |
| `src/Sections/Humans.Containers/ContainersResource.de.resx` |  |
| `src/Sections/Humans.Containers/ContainersResource.es.resx` |  |
| `src/Sections/Humans.Containers/ContainersResource.fr.resx` |  |
| `src/Sections/Humans.Containers/ContainersResource.it.resx` |  |
| `src/Sections/Humans.Containers/ContainersResource.nl.resx` |  |
| `src/Sections/Humans.Containers/ContainersResource.resx` |  |
| `src/Sections/Humans.Containers/Contracts/ContainerAuthorizationTarget.cs` |  |
| `src/Sections/Humans.Containers/Contracts/ContainerCardModel.cs` |  |
| `src/Sections/Humans.Containers/Contracts/ContainerOperationRequirement.cs` |  |
| `src/Sections/Humans.Containers/Contracts/ContainerViewModels.cs` |  |
| `src/Sections/Humans.Containers/Contracts/IContainerService.cs` |  |
| `src/Sections/Humans.Containers/Controllers/ContainerController.cs` |  |
| `src/Sections/Humans.Containers/Controllers/InventoryController.cs` |  |
| `src/Sections/Humans.Containers/Data/Configurations/ContainerConfiguration.cs` |  |
| `src/Sections/Humans.Containers/Data/Configurations/ContainerImageConfiguration.cs` |  |
| `src/Sections/Humans.Containers/Data/Configurations/ContainerPlacementConfiguration.cs` |  |
| `src/Sections/Humans.Containers/Data/ContainersDbContext.cs` |  |
| `src/Sections/Humans.Containers/Data/ContainersDbContextFactory.cs` |  |
| `src/Sections/Humans.Containers/Data/EventIdsHandover.cs` |  |
| `src/Sections/Humans.Containers/Data/IContainerRepository.cs` |  |
| `src/Sections/Humans.Containers/Data/Migrations/20260715084311_BaselineContainers.Designer.cs` | generated |
| `src/Sections/Humans.Containers/Data/Migrations/20260715084311_BaselineContainers.cs` |  |
| `src/Sections/Humans.Containers/Data/Migrations/20260820174009_ContainerImages.Designer.cs` | generated |
| `src/Sections/Humans.Containers/Data/Migrations/20260820174009_ContainerImages.cs` |  |
| `src/Sections/Humans.Containers/Data/Migrations/20261205141918_ContainerPlacementEventId.Designer.cs` | generated |
| `src/Sections/Humans.Containers/Data/Migrations/20261205141918_ContainerPlacementEventId.cs` |  |
| `src/Sections/Humans.Containers/Data/Migrations/20261212032620_ContainerInventory.Designer.cs` | generated |
| `src/Sections/Humans.Containers/Data/Migrations/20261212032620_ContainerInventory.cs` |  |
| `src/Sections/Humans.Containers/Data/Migrations/ContainersDbContextModelSnapshot.cs` | generated |
| `src/Sections/Humans.Containers/Data/Repository.cs` |  |
| `src/Sections/Humans.Containers/Docs/Containers.md` |  |
| `src/Sections/Humans.Containers/Docs/authorization.md` |  |
| `src/Sections/Humans.Containers/Docs/data-access.md` |  |
| `src/Sections/Humans.Containers/Docs/data-model.md` |  |
| `src/Sections/Humans.Containers/Docs/debt.yml` |  |
| `src/Sections/Humans.Containers/Docs/health.md` |  |
| `src/Sections/Humans.Containers/Domain/Container.cs` |  |
| `src/Sections/Humans.Containers/Domain/ContainerImage.cs` |  |
| `src/Sections/Humans.Containers/Domain/ContainerPlacement.cs` |  |
| `src/Sections/Humans.Containers/Humans.Containers.csproj` |  |
| `src/Sections/Humans.Containers/Models/ContainerIndexViewModel.cs` |  |
| `src/Sections/Humans.Containers/Properties/AssemblyInfo.cs` |  |
| `src/Sections/Humans.Containers/Section.cs` |  |
| `src/Sections/Humans.Containers/Services/ContainersAuditSubjectTypes.cs` |  |
| `src/Sections/Humans.Containers/Services/ContainersCaller.cs` |  |
| `src/Sections/Humans.Containers/Services/Demo/ContainersDemoStory.cs` |  |
| `src/Sections/Humans.Containers/Services/Service.cs` |  |
| `src/Sections/Humans.Containers/Views/Container/Index.cshtml` |  |
| `src/Sections/Humans.Containers/Views/Inventory/Edit.cshtml` |  |
| `src/Sections/Humans.Containers/Views/Inventory/Index.cshtml` |  |
| `src/Sections/Humans.Containers/Views/Shared/_ContainerCardModals.cshtml` |  |
| `src/Sections/Humans.Containers/Views/Shared/_ContainerCardRow.cshtml` |  |
| `src/Sections/Humans.Containers/Views/Shared/_ContainerFormFields.cshtml` |  |
| `src/Sections/Humans.Containers/Views/_ViewImports.cshtml` |  |
| `tests/Humans.Containers.Tests/Authorization/ContainerAuthorizationHandlerTests.cs` |  |
| `tests/Humans.Containers.Tests/ContainerValidationLocalizationTests.cs` |  |
| `tests/Humans.Containers.Tests/ContainersArchitectureTests.cs` |  |
| `tests/Humans.Containers.Tests/Humans.Containers.Tests.csproj` |  |
| `tests/Humans.Containers.Tests/Services/ServiceImageTests.cs` |  |
| `tests/Humans.Containers.Tests/Services/ServicePlacementTests.cs` |  |
| `tests/Humans.Containers.Tests/TestContainersCaller.cs` |  |
| `tests/Humans.Containers.Tests/TestEvents.cs` |  |

## Threads

| Thread | How it ran | Model | Findings |
|---|---|---|---|
| Shape | main |  |  |
| Behavior & bugs | main |  |  |
| Controller intent |  |  |  |
| Freshness |  |  |  |
| Conformance |  |  |  |
| Tests |  |  |  |
| Prose & surface |  |  |  |
| History |  |  |  |
| Comments |  |  |  |
| Inbox |  |  |  |

