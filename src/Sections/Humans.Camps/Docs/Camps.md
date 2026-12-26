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

### Who runs a camp

- **Camps-1.** A camp lead belongs to the camp, not to one season: a lead in any of its seasons manages the whole camp.
- **Camps-2.** The Camp Lead role is the only thing that makes a human a camp's lead.
- **Camps-3.** A Workshop Lead can submit events for the camp, as a Camp Lead can, but cannot manage the camp.

### What others can see

- **Camps-4.** A season that is not Active or Full is seen only by the camp's leads, Camps Admin, Board and Admin, with two exceptions (Camps-25 and Camps-26).
- **Camps-24.** Anyone who may not see a season gets "not found" on its page.
- **Camps-25.** Searching for a camp's exact id finds it whatever its status.
- **Camps-26.** City Planning's map names every camp with a season for the event, whatever its status.
- **Camps-5.** On a camp's page, a signed-in human sees another member, and the roles they hold, only if that member shares their [camping plan](features/free-camping.md) with them. The camp's leads, Camps Admin and Admin see everyone.
- **Camps-6.** In Camps, only the camp's leads, Camps Admin and Admin see which members have Early Entry.
- **Camps-7.** In the camp directory, only Camps Admin, Board and Admin see how many places of each camp role are filled.
- **Camps-27.** The camp directory never names the people who hold a camp role.
- **Camps-8.** A message to a camp carries the sender's email address only if the sender chose to share it.

### Registration and seasons

- **Camps-9.** A camp has at most one season per event.
- **Camps-10.** A camp can register or return only for an event whose registration is open.
- **Camps-11.** Only a Pending season can be approved or rejected, and a rejected season stays rejected.
- **Camps-12.** Only a Pending or Active season can be withdrawn, and only an Active season can be marked Full.
- **Camps-13.** Only Camps Admin and Admin can reactivate a season.
- **Camps-28.** A full season that is reactivated becomes Active.
- **Camps-29.** A withdrawn season that is reactivated becomes Pending and needs approval.
- **Camps-14.** Full is only a label: people can still ask to join, because Humans does not know everyone who is in the camp.
- **Camps-15.** From its name-lock date on, a season's name cannot change. Before that, renaming a season keeps the old name in the camp's name history.

### Members and roles

- **Camps-16.** Membership is for one season, and a human has at most one pending or active membership in it. Being removed or rejected does not stop them asking again.
- **Camps-17.** A human holds a given role at most once per season.
- **Camps-18.** A role never gets more people than it has slots. Lowering the number of slots removes nobody; the camp's leads decide who steps down.

### Early Entry

- **Camps-19.** A new Early Entry grant is refused once the season's slots are used. Lowering the number of slots takes nobody's Early Entry away.
- **Camps-20.** Leaving a camp normally takes away the member's Early Entry and frees their slot. Once the member has entered at the gate, that slot stays used.

### Deleting a camp

- **Camps-21.** A camp cannot be deleted while it has an order that cannot be deleted (Store-9) or an entry in the event guide whose history must be kept (Events-12).
- **Camps-22.** Deleting a camp also deletes what other sections keep for its seasons.
- **Camps-23.** If any part of deleting a camp fails, nothing is deleted.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone, signed in or not | Browse the directory, the camp pages and the Free Camping guide; read public camp data through the API |
| Any active member | Additionally: register a camp, ask to join one, withdraw their request, leave, write to a camp, and, with a ticket for the event, say where they are camping |
| Workshop Lead | Additionally: submit events for their camp |
| Camp lead | For their camp: edit its page, images and past names; bring it back for a new event; withdraw it or mark it Full; accept, refuse, add and remove members; assign roles; give Early Entry |
| Coordinator, or anyone else who manages a team's shifts | Additionally: view which camps have filled their required roles, and who holds each role |
| Board | View the Barrios admin pages |
| Camps Admin, Admin | All camp lead capabilities on every camp. Additionally: approve, reject and reactivate seasons; open and close registration; set name-lock dates and Early Entry slots; manage the role catalogue; download the camp export |
| Admin | Additionally: delete a camp |
| Holder of the `FreeCamping.Manage` permission | Edit the Free Camping guide and links, and see free campers who chose Private |

## Negative Access Rules

- Anonymous visitors **cannot** see who belongs to a camp, who holds its roles or who has Early Entry.
- Humans **cannot** edit a camp they do not lead, or act on another human's request or membership in it.
- Camp leads **cannot** approve, reject or reactivate a season, their own included.
- Camp leads **cannot** change the role catalogue, a name-lock date or the number of Early Entry slots.
- Board **cannot** change anything on the Barrios admin pages, or download the camp export.
- Camps Admin **cannot** delete a camp.
- A human who is not an active member of the camp that season **cannot** be given Early Entry; giving them a role makes them a member.
- Camp leads and admins **cannot** take Early Entry back from someone who has already entered the event.
- Visitors and members **cannot** see a camp's contact email or phone; only its edit page and the export show them.

## Concepts

- **Camp** or **barrio**: the community. It lasts from year to year.
- **Season**: one camp's registration for one event, with its own name, description, members and roles.
- **Season status**: Pending (waiting for review), Active, Full, Rejected or Withdrawn.
- **Membership**: a human's place in a camp for one season: Pending, Active or Removed.
- **Camp role**: a job every camp can fill, such as Camp Lead or Workshop Lead, with a number of slots and a minimum. A minimum of zero means nobody checks whether it is filled.
- **Name-lock date**: the day from which a season's name is fixed, in the association's time zone.
- **Camping plan**: a human's own answer to where they are camping, and who may see it.

## Triggers

- **Registering a camp** makes its creator an active member and Camp Lead, and leaves the season Pending.
- **A returning camp** gets last season's details but not its leads or members. It is Active at once if an earlier season was ever approved, otherwise Pending.
- **Accepting or refusing a join request**, or **giving someone a role**, notifies that human. Taking a role away does not.
- **Rejecting or withdrawing a season** tells everyone with a waiting request.
- **When a withdrawn season is approved again**, its waiting requests count again.
- **A new join request** shows that season's leads a waiting count, not a notification each. While the season has no lead, the leads of the camp's other seasons see it.
- **Writing to a camp** emails its contact address and notifies the leads of the season shown, or of the camp's other seasons while that one has none. A human can write to the same camp once every ten minutes.
- **Changes** to camps, seasons, members, roles, Early Entry and registration, and every download of the export, write an audit entry.
- **Early Entry** grants join the gate's list once the event has an Early Entry start.
- **A role with a short name** keeps a Google Group for its holders in each year; events of one year share it. A camp with nobody in the role is represented by its leads.
- **Merging accounts** moves memberships and roles to the surviving account. Its own camping plan wins, and a plan that moves becomes private.
- **A data export** includes every membership, role and camping plan. **Erasure** deletes them all.

## Architecture

**Owning services:** `CampService` (camps, seasons, members, Early Entry, camping plans), `CampRoleService` (role catalogue and assignments), `CampContactService` (messages to camps; owns no table)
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

- **Lead checks need the camp with all its seasons.** A renewed season starts without leads, so looking at that season alone locks its leads out.
- **Membership is not where someone camps.** Showing a human's camp to others must go through `GetVisibleCampingAsync`, or it leaks a private plan.
- **Reads go by event, not by year.** A year can hold several events. Only the public `/api/camps/{year}` and the `camps` tool take a year, and turn it into that year's events.
- **A camp can end up without a lead** if the system roles were never created: registration still succeeds and logs a warning.
- **An image file is deleted only after a fresh check** that no row points to it. A failed save must not lose a picture that was stored.
- **Removing a member removes their roles in the same save**, so nobody keeps a role in a camp they left.
- **Every season has an event.** Start-up files an older install's seasons under the closest one before it drops their year.
- **Camps reads City Planning's settings table once, in a handover**, to take over the Register page text. Nothing else may.

## Reference

- [Routes](routing.md): pages, actions and the public API
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [camps](features/Camps-feature.md), [camping plans and Free Camping](features/free-camping.md)
