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

- **Containers-1.** A container belongs to one camp or one department, not to an event; only its place, notes and sketch are per event.
- **Containers-3.** No two containers have the same number.
- **Containers-5.** A container stays in the inventory when its camp skips an event.
- **Containers-7.** Camp leads place their containers only while container placement is open.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active member | See placed containers on the map |
| Camp lead | Additionally: add, change and delete their own camp's containers and photos; place, clear and annotate them while container placement is open |
| City Planning team, Camps Admin, Admin | Everything above for every container, at any time. Additionally: the full inventory, department containers, the owner and the registration number |

## Concepts

- **Container**: one physical box, with the same record from year to year.
- **Department**: a top-level team that is not a system team. Only an active one can receive a container.
- **Registration number**: the code painted on the box, such as BB73.
- **Placement**: where a container stands at one event, with notes and a sketch for the crew that puts it there.

## Triggers

None.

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
