# section-doctor — Containers — 2026-12-24

- Invocation: unattended, started by the maintenance dispatcher (cloud)
- Anchor commit: `df431696b` (origin/main at branch point); branch `section-doctor/2026-12-24T061151Z`.
- Budget: 2.5h.
- PR: nobodies-collective/Humans#1506

## Assessment summary

The section is in good shape: one service, one class that decides access, one repository. The run
found one real defect, a new placement sketch that was dropped without a message when the remove box
was ticked too. The camp page also reread City Planning's switch to learn something the access check
had already told it, and several access rules had no test. The section docs left out the class that
decides access.

- Independence check: pass. Findings 1, 2 and 3 come from the target, not from a scan.
- Cache bypass: no cache.
- In flight: nobodies-collective/Humans#1499 (placements keyed by event) and
  nobodies-collective/Humans#1500 (account lookup) change lines here. The run kept off those lines.
- 2026-12-24: the camp page was captured on local demo data after the PR was opened. The map dialog was not opened live.

## Findings

1. In the placement notes dialog, ticking remove and choosing a new sketch in one save dropped the
   new sketch without a message, though the photo gallery accepts both.
2. The camp page worked out "lead, but placement closed" from the placement switch, although the
   Place check had already answered it.
3. No test pinned these access rules: a lead of one camp against another camp's container, a
   submitted camp id, a department's container, no active event, placement open at a different event,
   the owner list.
4. No test pinned these behaviours: separate places per event, the audit entry on clear, which
   departments may own a container, the registration number's format, taking another's number.
5. The camp page's empty message said "for this season yet", but containers do not belong to a season.
6. Section docs: data access left out `ContainersCaller` and the handover's read of
   `settings_events`; authorization left out the export and owner list checks; `Containers.md`
   misstated why names are restricted and what a department is, and its triggers missed the map
   scripts it describes; `health.md` described an older section.
7. Comments that were false: why the project references City Planning's contracts, what breaks when
   the handler registration goes, and a test comment saying a read creates settings.
8. Comments that repeated the code, an audit type the literal test left out, stray whitespace.
9. `ServiceImageTests` held three tests whose checks others already make.
10. City Planning's docs carry stale container claims, and one of its test files a dead enum.
11. The authorization inventory, the service data access map and the docs index carry stale container rows.
12. nobodies-collective/Humans#1333 is mostly built, but reads as if nothing is.
13. `Service` assigns the event id to rows it fetched by that id, and the repository's upsert can
    insert although callers only update.
14. `InventoryController` refuses a malformed owner beside the service's own rule, and the request size
    limit is written out on each action.
15. `Service.UpdateAsync` checks the name and photos before the caller; `Service.CreateAsync` does the reverse.
16. The question before deleting a container did not say that its photos and its places at every event
    go too (screen rule R49).
17. A refused add or edit on the camp page closes the dialog, loses what was typed, and shows no error
    at its field (screen rules R36 and R43).

## Debt verified

No open rows in Docs/debt.yml (preflight skipped 3f).

## Worked

- 1: a new sketch now wins over the remove tick, and the old file is still cleaned up. Test added. Reviewer approved.
- 2: the page shows what `Place` answers, and no longer calls City Planning itself. Reviewer approved the equivalence.
- 3, 4: tests added in `ServiceAccessTests`, `ServicePlacementTests` and `ServiceImageTests`. Breaking
  the camp match and the named event in `ContainersCaller` made them fail.
- 5: reworded in every language. English was "No containers registered for this season yet." and is
  now "No containers registered yet."
- 6: docs corrected, triggers added. The lines about years and unstamped placements are left to
  nobodies-collective/Humans#1499.
- 7, 8: false comments rewritten, repeating ones deleted, `Team` added to the literal test.
- 9: deleted. Reviewer named the test that keeps each: `CreateAsync_ImageRuleMessage_CarriesTheImageLimit`,
  `UpdateAsync_CleanupFails_KeepsCommittedGallery` and `ImageWrite_Fails_CleansOnlyUnreferencedFiles`.
- 10: filed as CITY-12 and CITY-13.
- 11: filed as CENTRAL-128.
- 12: commented on nobodies-collective/Humans#1333.
- 16: the question now says so, in every language.
- 17: filed as CONTAINERS-4; the fix reworks how the form answers, on City Planning's page too.

## Skipped

- 13: nobodies-collective/Humans#1499 edits these lines.
- 14: the controller is translating a form, and the constants are clearer to move once the open PRs land.
- 15: nothing is written or revealed before the caller is checked.

## Retro

**Selector.** Containers was a fair pick, though two open PRs already edited its service and
repository. They narrowed the strikes without blocking them.

**Wasted motion.** The haiku threads returned nothing the main read had not already seen.

**What striking revealed.** Little: the reading had found the defect and its cause before the first edit.

**What the target diff says.** The section gained an inventory and one access class since the last
run, and the old target knew neither. The new one is written around them.

## Needs Peter

- [x] merge conflict — merge main into this branch after nobodies-collective/Humans#1499?

## File coverage

| Path | Disposition |
|---|---|
| `src/Sections/Humans.Containers/Authorization/ContainerAuthorizationHandler.cs` | reviewed |
| `src/Sections/Humans.Containers/CallerBaseline.txt` | reviewed |
| `src/Sections/Humans.Containers/ContainersAuditActions.cs` | reviewed |
| `src/Sections/Humans.Containers/ContainersResource.ca.resx` | changed |
| `src/Sections/Humans.Containers/ContainersResource.cs` | reviewed |
| `src/Sections/Humans.Containers/ContainersResource.de.resx` | changed |
| `src/Sections/Humans.Containers/ContainersResource.es.resx` | changed |
| `src/Sections/Humans.Containers/ContainersResource.fr.resx` | changed |
| `src/Sections/Humans.Containers/ContainersResource.it.resx` | changed |
| `src/Sections/Humans.Containers/ContainersResource.nl.resx` | changed |
| `src/Sections/Humans.Containers/ContainersResource.resx` | changed |
| `src/Sections/Humans.Containers/Contracts/ContainerAuthorizationTarget.cs` | reviewed |
| `src/Sections/Humans.Containers/Contracts/ContainerCardModel.cs` | reviewed |
| `src/Sections/Humans.Containers/Contracts/ContainerOperationRequirement.cs` | reviewed |
| `src/Sections/Humans.Containers/Contracts/ContainerViewModels.cs` | reviewed |
| `src/Sections/Humans.Containers/Contracts/IContainerService.cs` | changed |
| `src/Sections/Humans.Containers/Controllers/ContainerController.cs` | changed |
| `src/Sections/Humans.Containers/Controllers/InventoryController.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/Configurations/ContainerConfiguration.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/Configurations/ContainerImageConfiguration.cs` | changed |
| `src/Sections/Humans.Containers/Data/Configurations/ContainerPlacementConfiguration.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/ContainersDbContext.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/ContainersDbContextFactory.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/EventIdsHandover.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/IContainerRepository.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/Migrations/20260715084311_BaselineContainers.Designer.cs` | generated |
| `src/Sections/Humans.Containers/Data/Migrations/20260715084311_BaselineContainers.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/Migrations/20260820174009_ContainerImages.Designer.cs` | generated |
| `src/Sections/Humans.Containers/Data/Migrations/20260820174009_ContainerImages.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/Migrations/20261205141918_ContainerPlacementEventId.Designer.cs` | generated |
| `src/Sections/Humans.Containers/Data/Migrations/20261205141918_ContainerPlacementEventId.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/Migrations/20261212032620_ContainerInventory.Designer.cs` | generated |
| `src/Sections/Humans.Containers/Data/Migrations/20261212032620_ContainerInventory.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/Migrations/20261223122421_RequirePlacementEventDropYear.Designer.cs` | generated |
| `src/Sections/Humans.Containers/Data/Migrations/20261223122421_RequirePlacementEventDropYear.cs` | reviewed |
| `src/Sections/Humans.Containers/Data/Migrations/ContainersDbContextModelSnapshot.cs` | generated |
| `src/Sections/Humans.Containers/Data/Repository.cs` | reviewed |
| `src/Sections/Humans.Containers/Docs/Containers.md` | changed |
| `src/Sections/Humans.Containers/Docs/authorization.md` | changed |
| `src/Sections/Humans.Containers/Docs/data-access.md` | changed |
| `src/Sections/Humans.Containers/Docs/data-model.md` | changed |
| `src/Sections/Humans.Containers/Docs/debt.yml` | changed |
| `src/Sections/Humans.Containers/Docs/health.md` | changed |
| `src/Sections/Humans.Containers/Domain/Container.cs` | reviewed |
| `src/Sections/Humans.Containers/Domain/ContainerImage.cs` | reviewed |
| `src/Sections/Humans.Containers/Domain/ContainerPlacement.cs` | reviewed |
| `src/Sections/Humans.Containers/Humans.Containers.csproj` | changed |
| `src/Sections/Humans.Containers/Models/ContainerIndexViewModel.cs` | changed |
| `src/Sections/Humans.Containers/Properties/AssemblyInfo.cs` | reviewed |
| `src/Sections/Humans.Containers/Section.cs` | reviewed |
| `src/Sections/Humans.Containers/Services/ContainersAuditSubjectTypes.cs` | changed |
| `src/Sections/Humans.Containers/Services/ContainersCaller.cs` | changed |
| `src/Sections/Humans.Containers/Services/Demo/ContainersDemoStory.cs` | reviewed |
| `src/Sections/Humans.Containers/Services/Service.cs` | changed |
| `src/Sections/Humans.Containers/Views/Container/Index.cshtml` | changed |
| `src/Sections/Humans.Containers/Views/Inventory/Edit.cshtml` | reviewed |
| `src/Sections/Humans.Containers/Views/Inventory/Index.cshtml` | reviewed |
| `src/Sections/Humans.Containers/Views/Shared/_ContainerCardModals.cshtml` | reviewed |
| `src/Sections/Humans.Containers/Views/Shared/_ContainerCardRow.cshtml` | changed |
| `src/Sections/Humans.Containers/Views/Shared/_ContainerFormFields.cshtml` | reviewed |
| `src/Sections/Humans.Containers/Views/_ViewImports.cshtml` | reviewed |
| `tests/Humans.Containers.Tests/Authorization/ContainerAuthorizationHandlerTests.cs` | changed |
| `tests/Humans.Containers.Tests/ContainerValidationLocalizationTests.cs` | reviewed |
| `tests/Humans.Containers.Tests/ContainersArchitectureTests.cs` | changed |
| `tests/Humans.Containers.Tests/Humans.Containers.Tests.csproj` | reviewed |
| `tests/Humans.Containers.Tests/Services/ServiceAccessTests.cs` | changed |
| `tests/Humans.Containers.Tests/Services/ServiceImageTests.cs` | changed |
| `tests/Humans.Containers.Tests/Services/ServicePlacementTests.cs` | changed |
| `tests/Humans.Containers.Tests/TestContainersCaller.cs` | reviewed |
| `tests/Humans.Containers.Tests/TestEvents.cs` | reviewed |

## Threads

| Thread | How it ran | Model | Findings |
|---|---|---|---|
| Shape | main |  | 2, 13, 15 |
| Behavior & bugs | main |  | 1 |
| Controller intent | subagent (`doctor-reader`) | opus | 2, 14 |
| Freshness | subagent (`doctor-reader`) | opus | 6, 10, 11 |
| Conformance | subagent (`general-purpose`) | haiku | none |
| Tests | subagent (`doctor-reader`) | opus | 3, 4, 9, 10 |
| Prose & surface | subagent (`general-purpose`) | haiku | none |
| History | subagent (`doctor-reader`) | opus | 7 |
| Comments | subagent (`doctor-reader`) | opus | 7, 8 |
| Inbox | subagent (`doctor-reader`) | opus | 5, 12 |

