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

Camps have roles the same way teams do: Camp Lead is a camp's coordinator role, and jobs like Leave No Trace lead belong to the camp's season. The board leaves camps out, because nobody goes there looking for a camp to lead.

**Out of scope.** System roles such as Admin are Auth's. Who belongs to a team is Teams'. Shifts and their signups are Shifts'. What a permission allows is decided in Permissions.

## Invariants

- **Roles-2.** Whoever holds a role on a team or camp is a member of it, and leaving it ends the role.
- **Roles-10.** A role's email address reaches all holders of the role and nobody else.
- **Roles-3.** A team or camp has at most one coordinator role.
- **Roles-4.** Only an Admin or a Roles Admin decides who gets a team's coordinator role. For a camp's, its leads and Camps Admin can too.
- **Roles-14.** `/Roles` lists only team roles with an empty place, never a camp's.
- **Roles-16.** The permissions of a role come and go with holding it.
- **Roles-17.** Anyone may step down from a team role they hold, the coordinator role included, and from nobody else's.
- **Roles-18.** The place ends the day after the last day, or at once when that is today. Until then they hold the role and can keep it.
- **Roles-19.** The run book of a team role is for its holders, whoever manages the team's roles, and Board, on a public role too. Only its holders and those managers change it.
- **Roles-20.** A holder may change their team role's description, and nothing else about it. When they couldn't have done so as a coordinator, whoever coordinates them is told.

## Actors & Roles

| Actor | May |
|-------|-----|
| Member | See the public roles, their holders and whom to talk to; for a team role they hold, read and change its run book, change its description, and step down |
| Coordinator | Make, change, fill, empty and delete the other roles of their department and its sub-teams |
| Camp lead, Camps Admin | The same for their camp, or every camp, its Camp Lead role included |
| Sub-team Manager | The same, for their sub-team |
| Board | See every role, private ones and run books too, and the overview at `/Roles/Admin`; change nothing |
| Roles Admin, Admin | Everything, for every role, coordinator roles and email addresses included |

## Concepts

- **Owner**: what a role belongs to: a team, a camp or a camp's season.
- **Role**: a standing responsibility with a description, a period, an estimate of hours and a number of places (slots).
- **Coordinator role**: the one role per owner that holds every permission there. On a sub-team its holder is the Sub-team Manager; on a camp, the Camp Lead.
- **Priority**: how badly each place needs filling: Critical, Important, Nice to have, or none.
- **Run book** ("How this role works"): what whoever has the role needs to know. It belongs to the role and stays when people leave.
- **Last day**: set by stepping down, on the holder's place.
- **Who to talk to**: the holders of the nearest coordinator role, looking upwards from the owner.

## Triggers

- **Someone steps down, or leaves the team**: whoever can fill the role gets an email, for each role.
- **Somebody is put in a team role**: they get an email, and nobody else in the role does.
- **A holder changes the description**: whoever coordinates them gets a notification.
- **Every day** (`roles-daily`): frees the places whose last day has passed.

## Architecture

**Owning services:** `RoleService` behind `CachingRoleService`, `RoleTextService` (run book, description and their history), `RoleStepDownService` (stepping down and emails), `RoleGoogleGroupSource` (role email addresses)
**Owned tables:** `role_definitions`, `role_assignments`, `role_text_versions`
**Caching:** every role with its holders in memory, cleared on every write. Run books and last days are in no cache.

| Public interface | For |
|---|---|
| `IRoleService` | Reading roles (Teams, Shifts, Camps) |
| `IRoleWrite` | Ending roles with a membership: `LeaveAsync` when someone leaves a team, which emails whoever can fill each role; `RemoveAsync` otherwise (Teams, Camps), which emails nobody; making, changing and filling a role as the signed-in person (Camps, for a new camp's first lead and the roles of its seasons) |
| `IRoleOwner` | A section whose things have roles implements it (Teams, and Camps for camps and their seasons). It makes the person a member first, or refuses, and says who may set its coordinators |
| `RolesCard` | The roles card on the team and camp pages |
| `IRoleSeeding` | Dev personas and tests |
| `RolesPolicies`, `RolesSystemRoles` | The policy of `/Roles/Admin` and the Roles Admin role |

What the code does on purpose, and a change could easily break:

- **The coordinator role lists no permissions.** It holds all of them, including ones added later. A key ticked on it would mean nothing.
- **Whether a role is the coordinator role changes only while it is empty.** Otherwise an edit would hand out every right on the team.
- **The email address field is for Admin and Roles Admin only, because saving it changes who gets the mail.** A camp's leads set their coordinators without getting it.
- **The run book is not on `RoleInfo`.** Every section reads that, and public pages show it.
- **Camp roles have no run book and no Step down.** A camp may not lose its last lead, and nothing checks that here yet.
- **Deleting an account keeps the texts that person saved, without their name.** They are the role's, not theirs.
- **An unassigned place is deleted.** The audit log is the only history of who held a role.
- **`IRoleWrite.RemoveAsync` checks nothing and takes the actor from the caller.** Every other write reads the signed-in person itself.
- **A stored permission key nobody declares any more disappears at the role's next edit.**
- **Name and address of a role are unique per owner by a check in the service**, not in the database.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Stepping down](features/stepping-down.md): run books, giving up a role and leaving a team
- [Planning through MCP](features/mcp-planning.md): the agent tools and their checks

Pages:

| Page | Shows |
|------|-------|
| `/Roles` | The board: every team role with an empty place that the viewer may see, most needed first |
| `/Roles/{kind}/{key}` | An owner's roles, to manage them, such as `/Roles/Team/cantina` |
| `/Roles/{kind}/{key}/{slug}` | One role |
| `/Roles/{kind}/{key}/{slug}/StepDown` | The form to step down from it |
| `/Roles/{kind}/{key}/{slug}/Edit/{text}` | Its `RunBook` or `Description`, to change it |
| `/Roles/{kind}/{key}/{slug}/History/{text}` | Every version of that text, to read or restore |
| `/Roles/Admin` | Every active team with its coordinators and open places |
