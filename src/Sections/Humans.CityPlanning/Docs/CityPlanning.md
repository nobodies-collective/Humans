<!-- freshness:triggers
  src/Sections/Humans.CityPlanning/**
  src/Sections/Humans.CityPlanning.Contracts/**
  src/Sections/Humans.Containers/Authorization/ContainerAuthorizationHandler.cs
  src/Sections/Humans.Containers/Contracts/ContainerOperationRequirement.cs
  src/Sections/Humans.Containers/Controllers/ContainerController.cs
-->
<!-- freshness:flag-on-change
  Polygon edit authorization (lead vs city-planning team vs CampsAdmin), placement-open gating, and history retention rules — review when CityPlanning service/entities/controllers change.
-->

# City Planning

## Purpose

City Planning shows everyone where things sit on the festival site, and lets the people responsible for a piece of it move that piece. Barrio leads draw their camp's footprint during a scheduled window and place their containers while container placement is open. Organisers (Admins, Camps Admins and the City Planning team) do both for anyone at any time, publish the site boundary and the official zones, and hand the data out as GeoJSON.

**What good looks like.** A lead finds their camp, draws it, sees conflicts before saving, and nobody loses a version (every save is kept and restorable). The schedule opens and closes itself; no one has to remember to press a button.

**Deliberate choices.** Overlap and out-of-bounds checks are advisory. History rows are never edited and are kept for the retention period. Container placement stays a manual open/close flag.

**Out of scope.** Snapping to boundaries, container placement history, and a generic map-feature model.

## Invariants

### Who may change the map

- **CityPlanning-1.** A camp lead can change only the placement of the camp they lead in the active event; leading it in another season gives no right.
- **CityPlanning-2.** Camp leads can draw a new placement for their camp only while camp placement is Open.
- **CityPlanning-19.** Camp leads can edit their camp's existing placement only while camp placement is Open or Changeable.
- **CityPlanning-4.** Map admins (Admin, Camps Admin and the City Planning team) can draw and edit the placement of any camp at any time.

### When placement is open

- **CityPlanning-5.** Camp placement follows the event's schedule, using the local date at the event, unless a map admin has forced it open or closed.
- **CityPlanning-6.** In the schedule, camp placement is Open from the opening day through the closing day, both days included.
- **CityPlanning-20.** In the schedule, camp placement is Changeable after the closing day, up to and including the last day for edits.
- **CityPlanning-7.** Camp placement is Closed while there is no active event.
- **CityPlanning-21.** Camp placement is Closed while the schedule has no opening day, unless a map admin has forced it open.
- **CityPlanning-22.** Without a closing day in the schedule, camp placement stays Open once it has opened.
- **CityPlanning-8.** A schedule whose days are out of order, or more than 366 days from the gate opening, is refused as a whole.
- **CityPlanning-9.** Container placement has no schedule: it is open or closed when a map admin says so.

### Placements and their history

- **CityPlanning-10.** A camp has at most one placement per season.
- **CityPlanning-11.** Every save and every restore of a camp's placement adds a version, with who did it and when.
- **CityPlanning-23.** A version of a camp's placement is never edited.
- **CityPlanning-12.** Old versions are deleted after the retention period; a camp's current placement never is.
- **CityPlanning-13.** Overlaps, crossing the boundary and a wrong sound zone give a warning and never block a save.
- **CityPlanning-14.** A shape that is not a real area on the map is refused, and nothing is saved.

### What members see

- **CityPlanning-16.** Every active member can see all placed camps and containers on the map.
- **CityPlanning-24.** Every active member can see the past versions of a camp's placement, with the burner name of whoever saved them.
- **CityPlanning-18.** A placement import saves an area only when its name or web address fits exactly one camp.
- **CityPlanning-25.** A placement import lists and skips every area that it cannot match to exactly one camp.

## Actors & Roles

A **map admin** is an Admin, a Camps Admin, or an active member of the City Planning team.

| Actor | Capabilities |
|-------|--------------|
| Any active member | View the overview map, the barrio map, past versions, and who else is on the barrio map; measure distances |
| Camp lead | Additionally: draw or change their own camp's placement, and place their own camp's containers, while each is open; download their own container placements |
| Map admin | All camp lead capabilities for every camp, at any time. Additionally: restore a version; set the schedule, force placement open or closed, and open or close container placement; upload the boundary and official zones; import and export placements; manage and print the event's containers |

## Negative Access Rules

- Anonymous visitors and members without an active account **cannot** see the map or join its live updates, even with an admin role.
- Members **cannot** change the placement of a camp they do not lead.
- Camp leads **cannot** restore an earlier version.
- Camp leads **cannot** export the camp placements.
- Camp leads **cannot** open the container map while container placement is closed, or for an event in which they lead no camp.
- Camp leads **cannot** open the map's admin page or change its settings.

## Concepts

- **Placement**: the area a camp takes up on the site, or the spot where a container goes. Members read "placement" on the map, never "polygon".
- **Boundary**: the edge of the area where camps may be placed.
- **Official zones**: named areas drawn over the map, such as sound zones.
- **Changeable**: the stretch after the closing day in which leads may still adjust what they drew.
- **City Planning team**: the team whose short name is set in the configuration.

## Triggers

- **Saving or restoring a camp's placement** updates the map of everyone who has it open.
- **Any change to the placement schedule, a forced opening or closing, the container switch, the boundary or the official zones** writes an audit entry with who did it.
- **Saving or restoring a camp's placement** adds a version (CityPlanning-11) instead of an audit entry.
- **Deleting a camp** deletes its placements and their versions.
- **Every day**, versions older than the retention period are deleted.

## Architecture

**Owning services:** `CityPlanningService` (settings, placements, history), `CityPlanningCaller` (who is a map admin), `CityPlanningHub` (live updates)
**Owned tables:** `city_settings`, `city_camp_polygons`, `city_camp_polygon_history`
**Caching:** none; few people use it and it is quick to read.

| Public interface | For |
|---|---|
| `ICityPlanningService` | Whether container placement is open, and who is on the City Planning team (Containers) |

What the code does on purpose, and a change could easily break:

- **The contracts are a separate project** because Containers and City Planning need each other.
- **Containers checks container writes itself.** The placement API lives here, but the rules for who may place a container are in Containers.
- **The live channel checks for an active account itself.** SignalR does not run the site's membership filter.
- **Only the barrio map is live.** Containers are placed by one person at a time, so that map has no live channel.
- **Shapes are stored as text, not as a queryable type.** The app only passes them to the map whole.
- **An import is ordinary saves from the browser**, one per camp. One failure does not undo the others, and each success gets its own version.
- **Reading settings never creates a row.** The first change by a map admin does.
- **No export or erasure contributor.** A placement belongs to the camp; its editor's id only says who acted ([provenance](../../../../docs/architecture/design-rules.md#personal-data-obligations)). Erasing that person renames their account in Users, so the id no longer names them.

## Reference

- [Routes](routing.md): pages, actions, API and live channel
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [site map](features/city-planning.md)
