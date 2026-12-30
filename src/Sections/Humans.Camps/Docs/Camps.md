<!-- freshness:triggers
  src/Sections/Humans.Camps/**
  src/Sections/Humans.Camps.Contracts/**
-->
<!-- freshness:flag-on-change
  Camp/Season lifecycle, lead/membership authorization, event settings, and notification triggers — review when Camp services/entities/controllers/auth handlers change.
-->

# Camps

## Purpose

Camps are the themed communities, also called barrios, that people build and live in at the event. This section holds the public directory of camps, each camp's registration for an event, and who belongs to a camp and what they do there. It also lets people say where they are camping, including outside any camp.

**What good looks like.** A visitor finds a camp that suits them and can write to it. A returning camp signs up for a new event in minutes. Organisers can see which camps are coming, who is responsible for what in each, and which roles are still empty. Everyone decides for themselves who can see where they camp.

**Deliberate choices.** Each camp takes on members in its own way; Humans only records the result. A camp that was approved once does not need review again. All camps share one catalogue of roles, so they can be compared.

**Out of scope.** Where a camp sits on the site (City Planning), its containers (Containers), its programme (Events), what it orders (Store), and tickets.

## Invariants

- **Camps-1.** A camp lead belongs to the camp, not to one season.
- **Camps-4.** Only Active and Full seasons are public.
- **Camps-5.** Other members see that someone belongs to a camp only if that person shares their camping plan with them. Everyone signed in sees who holds its public roles.
- **Camps-27.** The camp directory never publicly names the people who hold a camp role.
- **Camps-14.** A full camp still takes join requests: Full is only a label.
- **Camps-20.** Leaving a camp takes away the Early Entry that the camp gave, and frees the slot if it was not used yet.
- **Camps-9.** A camp has at most one season per event.
- **Camps-19.** A camp never gives more Early Entry than it has slots for.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone, signed in or not | Browse the directory, the camp pages and the Free Camping guide; read public camp data through the API |
| Any signed-in human | Additionally: register a camp, ask to join one, withdraw their request, leave, write to a camp, and, with a ticket for the event, say where they are camping |
| Workshop Lead | Additionally: submit events for their camp’s assigned season |
| Camp lead | For their camp: edit its page, images and past names; bring it back for a new event; withdraw it or mark it Full; accept, refuse, add and remove members; assign roles; give Early Entry |
| Coordinator, or anyone else who manages a team's shifts | Additionally: view which camps have filled their required roles, and who holds each role |
| Board | View the Barrios admin pages |
| Camps Admin, Admin | All camp lead capabilities on every camp. Additionally: approve, reject and reactivate seasons; open and close registration; set name-lock dates and Early Entry slots; manage the role catalogue; download the camp export |
| Admin | Additionally: delete a camp |
| Holder of the `FreeCamping.Manage` permission | Edit the Free Camping guide and links, and see free campers who chose Private |

## Concepts

- **Camp** or **barrio**: the community. It lasts from year to year.
- **Season**: one camp's registration for one event, with its own name, description, members and roles. The Camp Lead role is the camp's.
- **Season status**: Pending (waiting for review), Active, Full, Rejected or Withdrawn.
- **Membership**: a human's place in a camp for one season: Pending, Active or Removed.
- **Camp role**: a job every camp can fill, such as Camp Lead or Workshop Lead, with a number of slots and a minimum. The slots can depend on how many humans the camp expects; none means a camp that size doesn't need the role. A minimum of zero means nobody checks whether it is filled.
- **Name-lock date**: the day from which a season's name is fixed.
- **Camping plan**: a human's own answer to where they are camping, and who may see it.

## Triggers

- **A returning camp** gets last season's details and keeps its leads, but not last season's members.
- **A returning camp** is Active at once if an earlier season was ever approved, and otherwise Pending.

## Architecture

**Owning services:** `CampService` (camps, seasons, members, Early Entry, camping plans), `CampRoleService` (role catalogue), `CampSeasonRoles` and `CampLeads` (who holds them, in Roles), `CampContactService` (messages to camps; owns no table)
**Owned tables:** `camps`, `camp_seasons`, `camp_members`, `camp_images`, `camp_historical_names`, `camp_settings`, `camp_event_settings`, `camping_plans`, `camp_role_definitions`, `camp_role_assignments`
**Caching:** `CachingCampService` keeps every camp with its seasons and members in memory. Who may see a camping plan is worked out per viewer and never cached.

| Public interface | For |
|---|---|
| `ICampService` | Camps, seasons and leads (City Planning, Containers, Events and others) |
| `ICampLeadDirectory` | Who leads any camp at any event (the Barrio Leads team) |
| `ICampRoleService`, `ICampContactService` | Roles, and messages to a camp |
| `ICampPart` | Other sections' panels on the camp page |
| `ICampDeletionListener` | Sections that delete their own data when a camp goes |
| `CampOperationRequirement`, `HumansCampControllerBase` | The "may this human act for this camp" check, for sections with camp pages |
| `ICampSeeding`, `ICampRoleSeeding` | Development data only |

What the code does on purpose, and a change could easily break:

- **A camp's leads are the holders of its coordinator role in [Roles](../../Humans.Roles/Docs/Roles.md)**, run on the camp's role pages there, as a team's are. They are never cached here. The other roles are the same, owned by the season. The Camp Lead row in Camps' own catalogue gives a new camp's number of places and the Google Group.
- **A season's roles follow the catalogue and the camp's size.** Saving either updates the seasons' roles in Roles, for the active event and those open for registration when it is the catalogue. A place somebody holds is never taken away.
- **Holders are read from two places** until the `camps.move-leads` and `camps.move-season-roles` handovers are retired: Roles, and assignments not moved yet.
- **Membership is not where someone camps.** Showing a human's camp to others must go through `GetVisibleCampingAsync`, or it leaks a private plan.
- **Reads go by event, not by year.** A year can hold several events. Only the public `/api/camps/{year}` and the `camps` tool take a year, and turn it into that year's events.
- **An image file is deleted only after a fresh check** that no row points to it. A failed save must not lose a picture that was stored.
- **Removing a member removes their roles**, so nobody keeps a role, or the lead, in a camp they left. Withdrawing a request that was never accepted leaves the lead alone.

## Reference

- [Routes](routing.md): pages, actions and the public API
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [camps](features/Camps-feature.md), [camping plans and Free Camping](features/free-camping.md)
