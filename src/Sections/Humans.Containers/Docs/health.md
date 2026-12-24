# Containers — Health

Target shape, regenerated every section-doctor run and diffed against the previous one.
Scores live on the run's PR (surface report), never here.

## 1. What the section does

Camps and departments keep their gear in shipping containers that outlast any one event. The
section remembers each box: its owner, painted number, description and photos, and where it stands
at each event. A camp lead looks after their own camp's boxes from the camp's page, all year. While
placement is open for an event, the lead also puts each box on that event's map and leaves notes and
a sketch for the crew that moves it. The people who run the map do the same for every box at any
time, and they alone keep the full inventory: department boxes, owners and numbers.

## 2. The shapes

| Shape | Question it answers | Surface |
|---|---|---|
| Container list | which containers does this camp, or everyone, have; this one? | `GetByCampAsync`, `GetAllAsync`, `GetByIdAsync` |
| Container write | add, change or remove a container and its photos | `CreateAsync`, `UpdateAsync`, `DeleteAsync` over `ContainerData` |
| Inventory edit | whose box is it, and what number is on it? | the same writes carrying an `InventoryEdit`, plus `Service.GetOwnersAsync` for the owner list |
| Placement at an event | where is it; put it there; take it off; annotate it | `GetPlacementsForEventAsync`, `SavePlacementAsync`, `ClearPlacementAsync`, `UpdatePlacementNotesAsync` |
| Event overview | every camp at the event with its containers and places | `GetAdminOverviewAsync` |
| Export | the placed containers I may see, as map data | `ExportPlacementsAsGeoJsonAsync` |
| May this person? | Manage, or Place at an event, on a camp's containers | `ContainersCaller`, reached by pages through `ContainerOperationRequirement` and `ContainerAuthorizationTarget` |
| Card rendering | one row, its dialogs and its form, on two pages | `_ContainerCardRow`, `_ContainerCardModals`, `_ContainerFormFields` over `ContainerCardModel` |

Pages owned: `/Camp/{slug}/Containers` with its create, edit and delete posts, and
`/Containers/Admin` with its editor. City Planning hosts the map, the event's admin page, the
printed sheets and the placement API over this section's service. No jobs and no config keys.

## 3. Structure

One contract folder, a controller for the camp page and one for the inventory, one service, one
class that knows who may do what, one repository over the section's tables, one resource set, a demo
story, and a start-up handover that will leave with the year column.

**One rule for who may do what.** `ContainersCaller` decides; the service asks it before a write,
and the authorization handler only adapts it for pages. A page asks what the person may do and
shows the answer. It does not work the answer out again from the placement switch.

**Expected refusals are values, not exceptions.** A write a person can get wrong returns
`ContainerMutationResult<T>`: the DTO, or a refusal key with its arguments, which the page
localizes. Missing rows, refused access and failed dependencies throw.

**The inventory is the same write with more in it.** Only `InventoryEdit`, which other sections
cannot construct, moves a container to another owner or changes its number.

**View models exist only where they hold something the DTO does not.** The page, card and form
models each do. A container and its placement go to the views as DTOs.

**One way to drop a file.** Files are deleted only once nothing in the database points at them,
through one best-effort helper that ignores request cancellation and logs a failure.

## 4. Invariants

- Nothing is written before `ContainersCaller` has passed the caller. A change to an existing
  container is judged on its stored camp, never a submitted one; a new one on the camp it is for.
  Admin, Camps Admin and the City Planning team pass; a lead passes for a camp they lead in the
  event; a department's container has no lead branch: `ContainersCaller.RequireAsync`,
  `Service.UpdateAsync`.
- Placement being open gates Place for leads, and never gates Manage: `ContainersCaller.cs#AllowsAsync`.
- A container has exactly one owner, a camp or a department, and a newly chosen department is an
  active, non-system top-level team: `Service.cs#SetInventoryAsync`.
- A registration number is unique, uppercase letters and digits: `Service.cs#SetInventoryAsync`.
- A container has at most five photos, counting the old column-held one; photos removed in the same
  request free their room first: `Service.cs#ValidateImageCount`, `Service.UpdateAsync`.
- An image's type, size, file name and extension are checked before any file is stored:
  `Service.cs#ValidateImage`.
- Every multi-photo post here raises the request size limit, so the per-image check answers rather
  than the server: `ContainerController.Create`, `ContainerController.Edit`, `InventoryController.Edit`.
- A placement's shape is a closed polygon with in-range coordinates, a centre and a rotation:
  `Service.cs#IsValidContainerPlacementGeoJson`.
- Saving a place leaves notes and sketch alone: `Repository.SavePlacementGeometryAsync`. Clearing
  one keeps the row while it has either: `Service.ClearPlacementAsync`. Annotating needs an existing
  row: `Service.UpdatePlacementNotesAsync`.
- Deleting a container deletes its photo rows and every event's placement in one save, then the
  files of both: `Repository.DeleteAsync`, `Service.DeleteAsync`.
- Every write is audited under a persisted literal type: `ContainersAuditSubjectTypes.cs#ContainersAuditSubjectTypes`.
- A name never holds `<`, `>` or `$`: `Service.cs#ValidateName`.

## 5. Seams

- **Placements keyed by event instead of year.** The key still holds the year, so two events in one
  year would share a row. The change is under way outside this run.
- **Retiring the old photo columns** on `containers`. Specified, not built. The empty-id photo and
  its branches in `Service` stay until then.
- **An inventory view that says which containers are at this event**, asked for in
  nobodies-collective/Humans#1333. Not built.

## 6. Deliberately not done

- **No caching decorator.** Small data, rare writes.
- **No separate read interface.** City Planning, the only consumer, also writes.
- **No `Contracts` project.** City Planning references this project directly.
- **Placement API and event admin page stay in City Planning.** Their addresses are City Planning's.
- **Lead editing is not tied to the placement switch.** Peter, 2026-08-16: intended; re-evaluate
  December 2026.
- **Department members get no rights over their department's containers.** The map admins hold them.

## Load-bearing weirdness

- `container_images` has a real cascading key to its container; `container_placements` has none, so
  the repository deletes placements itself.
- `Contracts/` carries form and card models because City Planning hosts container forms and renders
  this section's partials, which live here to use `ContainersResource`.
- Audit entity types are literals, not `nameof`: they are stored on audit rows.
- `Service.cs#ValidateName` and the pattern on `ContainerFormModel` ban the same characters on
  purpose: the form explains, the service protects every caller.
- A target with no event means the active one. With none active, a lead is refused and a map admin
  gets a 404 on the camp page.
- "Annotated but not on the map" is a real state, and the pages show it.
- Inventory refusals that only a map admin can meet are English sentences used as their own key;
  operator pages are exempt from translation.
- The demo story passes its actor and planned id into internal overloads, because it runs with no
  signed-in caller.

## History

| Date | Headline | PR |
|---|---|---|
| 2026-08-16 | Doc-code alignment (phase gate, `HumansDbContext`), dead `GetPlacementAsync` removed, 5 tests added, clear-placement flow localized, 3 dead resx keys deleted | peterdrier/Humans#1341 |
| 2026-09-08 | View-model layer collapsed into the DTOs (URL field renamed, dead surface deleted), camp container page fully localized, placement/audit/request-size invariants pinned, section docs and comments realigned; health.md moved to the target-shape format | peterdrier/Humans#1620 |
| 2026-10-15 | Doc claims realigned with the code (GeoJSON validation owner, placement-image cleanup, full API list), one best-effort file-delete helper, dead `ForCamp` factory removed, content-type and Map Admin Place tests added | peterdrier/Humans#1983 |
| 2026-12-24 | A new placement sketch is no longer lost when the remove box is ticked too; the camp page asks the access rule instead of rereading the placement switch; what a lead is refused is pinned by tests; target rewritten for the inventory and `ContainersCaller` | nobodies-collective/Humans#1506 |
