<!-- freshness:triggers
  src/Sections/Humans.Roles/**
  src/Sections/Humans.Teams/Services/TeamService.cs
-->
<!-- freshness:flag-on-change
  Who manages an owner's roles (coordinator of the owner or an ancestor, Admin, RolesAdmin; coordinator roles admin-only), the assign path asking the owner section first, and RemoveAsync before a membership ends.
-->

# Roles

## Purpose

Roles records who is responsible for what. A team has standing jobs that outlive any one person: Cantina coordinator, Cantina shift planner, Power lead. Each is a role with a number of places, and people sit in them. A role can also carry permissions, so whoever takes it on can do the job in the app from that moment.

**What good looks like.** Any member can see which roles exist, who holds them, which are empty and whom to ask. A coordinator fills the roles of their own team without an admin. When someone leaves the team, their roles and the rights that came with them go too.

**Deliberate choices.** Roles carry over from event to event. The coordinator role holds everything its team can do, and only an Admin or Roles Admin decides who gets it. A role can have an email address, which reaches its holders and nobody else.

Camps have roles the same way teams do: Camp Lead is a camp's coordinator role. The board leaves camps out, because nobody goes there looking for a camp to lead.

**Out of scope.** System roles such as Admin are Auth's. Who belongs to a team is Teams'. Shifts and their signups are Shifts'. What a permission allows is decided in Permissions.

## Invariants

**Who holds a role**

- **Roles-1.** A person takes at most one place in a role, and a place has one holder.
- **Roles-2.** Someone who holds a role on a team is a member of that team. A camp's leads are members of the camp.
- **Roles-3.** A team or camp has at most one coordinator role.
- **Roles-4.** Only an Admin or a Roles Admin makes, changes, fills, empties or deletes a team's coordinator role. A camp's leads and Camps Admin do so for their camp's.
- **Roles-5.** Everyone else who manages roles does so by holding the coordinator role on that team or its department; no other role gives that right.
- **Roles-6.** A role gives a permission only where that permission can apply to its team.
- **Roles-7.** An edit never removes a place somebody holds.
- **Roles-8.** Nobody makes, edits or fills a role on an inactive team or a system team.
- **Roles-13.** Roles only apply to current users, never to merged or deleted accounts.

**Who sees a role**

- **Roles-9.** A private role, and any role on a hidden team or on a camp with no approved season, is seen only by those who manage that owner's roles, Admin, Roles Admin and Board.
- **Roles-14.** `/Roles` and `/Roles/Admin` list no camp roles, and `/Roles` only roles with an empty place.

**Email address**

- **Roles-10.** A role's email address reaches exactly its holders, and only an Admin or a Roles Admin sets it.

**Records and personal data**

- **Roles-11.** Every role made, changed or deleted, and every person who is given or loses one by hand, is audited with who did it.
- **Roles-12.** The personal-data export lists a person's roles with the team and the date; erasing the person empties their places.

## Actors & Roles

| Actor | May |
|-------|-----|
| Member | See the public roles, their holders and whom to talk to |
| Coordinator | Make, change, fill, empty and delete the other roles of their department and its sub-teams |
| Camp lead, Camps Admin | The same for their camp, or every camp, its Camp Lead role included |
| Sub-team Manager | The same, for their sub-team |
| Board | See every role, private ones too, and the overview at `/Roles/Admin`; change nothing |
| Roles Admin, Admin | Everything, for every role, coordinator roles and email addresses included |

## Negative Access Rules

- A team's coordinator **cannot** change who holds a coordinator role, not even their own.
- A coordinator **cannot** manage roles on a parent or neighbouring team, or open `/Roles/Admin`.
- A Teams Admin **cannot** manage roles through that role alone.
- A Roles Admin **does not** hold any permission through being Roles Admin.
- Nobody **can** see the roles of an inactive team on the board or a role page.

## Concepts

- **Owner**: what a role belongs to: a team or a camp.
- **Role**: a standing responsibility with a description, a period, an estimate of hours and a number of places (slots).
- **Coordinator role**: the one role per owner that holds every permission there. On a sub-team its holder is the Sub-team Manager; on a camp, the Camp Lead.
- **Priority**: how badly each place needs filling: Critical, Important, Nice to have, or none.
- **Who to talk to**: the holders of the nearest coordinator role, looking upwards from the owner.

## Triggers

- When someone is given a role on a team or camp they are not in, its section adds them to it; a camp to its latest season.
- When someone leaves a team or camp or is removed, when the team is deactivated, or when their account is deleted, their roles there end.
- When a coordinator role changes hands, the rights move at once. The Coordinators team follows.
- When a role with an email address changes hands, its Google Group is synced.
- When a role gets an address that something else in Humans uses, it is saved with a warning, and Google stops syncing that group until one lets go. Another role's address is refused.
- When an address is cleared or the role is deleted, the Google Group stays as it was.
- When accounts merge, the surviving account takes over the places. A role both held is kept once.

## Architecture

**Owning services:** `RoleService` behind `CachingRoleService`, `RoleGoogleGroupSource` (role email addresses)
**Owned tables:** `role_definitions`, `role_assignments`
**Caching:** every role with its holders in memory, cleared on every write.

| Public interface | For |
|---|---|
| `IRoleService` | Reading roles (Teams, Shifts, Camps) |
| `IRoleWrite` | Ending roles with a membership (Teams, Camps); making, filling and deleting a role as the signed-in person (Camps, for a new camp's first lead and a deleted camp) |
| `IRoleOwner` | A section whose things have roles implements it (Teams, Camps). It makes the person a member first, or refuses, and says who may set its coordinators and whether the board lists its kind |
| `RolesCard` | The roles card on the team and camp pages |
| `IRoleSeeding` | Dev personas and tests |
| `RolesPolicies`, `RolesSystemRoles` | The policy of `/Roles/Admin` and the Roles Admin role |

What the code does on purpose, and a change could easily break:

- **The coordinator role lists no permissions.** It holds all of them, including ones added later. A key ticked on it would mean nothing.
- **Whether a role is the coordinator role changes only while it is empty.** Otherwise an edit would hand out every right on the team.
- **The email address field is for Admin and Roles Admin only, because saving it changes who gets the mail.** A camp's leads set their coordinators without getting it.
- **An unassigned place is deleted.** The audit log is the only history of who held a role.
- **`IRoleWrite.RemoveAsync` checks nothing and takes the actor from the caller.** Every other write reads the signed-in person itself.
- **A stored permission key nobody declares any more disappears at the role's next edit.**
- **Name and address of a role are unique per owner by a check in the service**, not in the database.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Planning through MCP](features/mcp-planning.md): the agent tools and their checks

Pages:

| Page | Shows |
|------|-------|
| `/Roles` | The board: every team role with an empty place that the viewer may see, most needed first |
| `/Roles/{kind}/{key}` | An owner's roles, to manage them, such as `/Roles/Team/cantina` |
| `/Roles/{kind}/{key}/{slug}` | One role |
| `/Roles/Admin` | Every active team with its coordinators and open places |
