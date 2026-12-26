<!-- freshness:triggers
  src/Sections/Humans.Containers/**
  src/Sections/Humans.CityPlanning/Controllers/CityPlanningController.cs
  src/Sections/Humans.CityPlanning/Controllers/CityPlanningApiController.cs
  src/Sections/Humans.CityPlanning/Views/_ViewImports.cshtml
  src/Sections/Humans.CityPlanning/Views/CityPlanning/Containers.cshtml
  src/Sections/Humans.CityPlanning/Views/CityPlanning/ContainerMap.cshtml
  src/Sections/Humans.CityPlanning/wwwroot/js/city-planning/container-map/**
  src/Sections/Humans.CityPlanning/wwwroot/js/city-planning/main.js
-->
<!-- freshness:flag-on-change
  Container CRUD authorization (lead vs CampsAdmin vs city-planning team), placement phase gating, and image storage path — review when Container services/entities/controllers/auth handlers change.
-->

# Containers

## Purpose

Camps and departments store their gear in shipping containers that stay with them from year to year. This section is the inventory of those containers: who owns each one, the number painted on it, what it looks like, and where it should stand at each event.

**What good looks like.** The crew that moves the containers knows which box goes where, and how, without having to ask anyone. A camp enters its container once and only has to place it again for the next event. Organisers can find any container by its number, including those of camps that skip a year.

**Deliberate choices.** A container belongs to a camp or a department, not to an event; only its place on the map belongs to an event. The number can be left empty until someone has read it off the box. Leads keep their own containers up to date but cannot change a number or hand a container to another owner.

**Out of scope.** The map itself and when placement is open (City Planning), and everything inside a container.

## Invariants

### Containers

- **Containers-1.** Every container belongs to exactly one camp or one department.
- **Containers-2.** A container can be given only to a real camp or to an active department.
- **Containers-3.** No two containers have the same registration number, but a container may have none.
- **Containers-4.** A container has at most five photos.
- **Containers-5.** If a camp skips an event, its containers stay in the inventory.

### Placement

- **Containers-6.** A container has its own place, notes and sketch for each event.
- **Containers-7.** A camp's leads can place, clear or annotate its containers only for an event in which they lead that camp, and only while container placement is open for that event.
- **Containers-12.** Admin, Camps Admin and the City Planning team can place, clear or annotate any container at any time.
- **Containers-8.** Clearing a container's location keeps its notes and sketch.

### Who sees and changes what

- **Containers-9.** A camp's leads can add, change and delete its containers all year, as long as they lead the camp in the active event.
- **Containers-10.** Every active member can see where a container is placed, with its name, description, notes and sketch.
- **Containers-13.** On the map, a container's registration number, photo and department are shown only to people who may place that container.
- **Containers-11.** Deleting a container deletes its photos and its places at every event.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active member | See placed containers on the map |
| Camp lead | Additionally: add, change and delete their own camp's containers and photos; place, clear and annotate them while container placement is open |
| City Planning team, Camps Admin, Admin | Everything above for every container, at any time. Additionally: the full inventory, department containers, the owner and the registration number |

## Negative Access Rules

- Members **cannot** change any container unless they lead the camp that owns it.
- Department members and coordinators **cannot** change their department's containers.
- Camp leads **cannot** change another camp's containers.
- Camp leads **cannot** change a container's owner.
- Camp leads **cannot** fill in or change a container's registration number.
- Camp leads **cannot** open the inventory.
- Camp leads **cannot** change any container while there is no active event.

## Concepts

- **Container**: one physical box, with the same record from year to year.
- **Department**: a top-level team that is not a system team. Only an active one can receive a container.
- **Registration number**: the code painted on the box, such as BB73.
- **Placement**: where a container stands at one event, with notes and a sketch for the crew that puts it there.

## Triggers

- **Adding, changing, placing, clearing, annotating or deleting a container** writes an audit entry.
- **Changing a container's owner or registration number** records both the old and the new one in the audit entry.
- **Deleting a container or a photo** also deletes the picture files.

## Architecture

**Owning services:** `Service` (containers, photos, placements), `ContainersCaller` (who may do what)
**Owned tables:** `containers`, `container_images`, `container_placements`
**Caching:** none; the inventory is small and seldom changes.

| Public interface | For |
|---|---|
| `IContainerService` | City Planning's map and its container admin pages |
| `ContainerOperationRequirement`, the form and card models | City Planning's pages, which show and edit containers |

What the code does on purpose, and a change could easily break:

- **Changing a container and placing it are different rights.** Only placing depends on the switch in City Planning.
- **The first photo can be an old one**, stored on the container itself and addressed by an empty id. It counts towards the five.
- **The direction of a container is saved inside its shape**, with its centre. The map cannot rebuild it from the corners alone.
- **The database does not delete placements with their container**; the service does it in the same save.
- **Names cannot hold `<`, `>` or `$`**, because the map's scripts put them into text templates and HTML.
- **The container cards live here, not in City Planning**, although both show them, because their wording belongs to this section.

## Reference

- Pages: `/Camp/{slug}/Containers` for a camp, `/Containers/Admin` for the inventory. The map and placement API are [City Planning's](../../Humans.CityPlanning/Docs/routing.md).
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [site map](../../Humans.CityPlanning/Docs/features/city-planning.md), which includes containers
