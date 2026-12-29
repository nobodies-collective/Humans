<!-- freshness:triggers
  src/Sections/Humans.Teams/**
  src/Sections/Humans.Teams.Contracts/**
  src/Humans.Base/Constants/SystemTeamIds.cs
-->
<!-- freshness:flag-on-change
  Department/sub-team hierarchy rules, system-team automation, coordinator-vs-manager scope, hidden/promoted team visibility, and SystemTeamIds constants — review when Teams services/entities/controllers/auth handlers change.
-->

# Teams

## Purpose

Teams is how the collective organises people around shared work. It holds who belongs to which department or project, who coordinates it, which named roles exist and who fills them, and it keeps the computed system teams (Volunteers, Coordinators, Barrio Leads) in step with the facts other sections hold.

**What good looks like.** Any section can ask "which teams exist, who is in them, who coordinates them" from one cached read, without knowing how Teams stores it. Every membership change a person or the sync makes is audited and reaches Google. A coordinator runs their own team without an admin; an admin never has to fix a system team by hand.

**Deliberate choices.** One level of nesting only. System teams are computed, never edited. Hidden teams are an old way to give Drive access; only admins see them. Google resources belong to Google; Teams only says who should have access.

**Out of scope.** Shift rotas (Shifts), Google resource administration (Google), the early-entry roster itself (EarlyEntry), tier applications and the governance bodies (Governance).

## Invariants

- **Teams-1.** A sub-team always sits directly under one department, never under another sub-team.
- **Teams-2.** On the team page and for Google access, the members of a sub-team count as members of its department.
- **Teams-3.** The members of a system team are computed, never changed by hand.
- **Teams-15.** An early-entry grant counts only for the active event, on an active team with early entry switched on.
- **Teams-4.** An open team takes a member at once; a team that asks for approval waits until someone who runs it says yes.
- **Teams-16.** Only a team's own coordinators send mail as that team.

## Actors & Roles

| Actor | May |
|-------|-----|
| Anyone, signed in or not | Browse the directory and the tree, read public team pages |
| Member | See team pages, join or ask to join, leave, withdraw a request, see their own teams |
| Coordinator (holds `Team.Manage` on a department) | Manage members, requests, the team page and early entry of the department and its sub-teams; send as their team |
| Sub-team Manager (holds it on a sub-team) | The same, for that sub-team only |
| Early Entry Admin | Manage early entry on any team where it is on |
| Teams Admin | Everything a coordinator may on every team, except sending as it; create teams and change their settings |
| Board | Read the summary, every team's settings and members, hidden teams, and the roster with legal names |
| Admin | Everything a Teams Admin may, plus: deactivate a team, erase a deactivated team's members, set the sensitive mark |

A team's named roles are managed in [Roles](../../Humans.Roles/Docs/Roles.md), its files and groups in [Google](../../Humans.Google/Docs/Google.md).

## Concepts

- **Department**: a team without a parent. **Sub-team**: a team under a department.
- **System team**: a team whose members are computed: Volunteers, Coordinators, Barrio Leads. The old Board, Asociados and Colaboradors teams are inactive; Governance keeps those bodies.
- **Coordinator**: holds the coordinator role on a department. **Sub-team Manager**: holds it on a sub-team, and is not in the Coordinators team.
- **Hidden team**: left out everywhere for ordinary members. **Sensitive team**: asks for confirmation before it gains a member. **Promoted sub-team**: also listed in the directory.
- **Deactivated team**: made inactive through the Admin deactivation action, with its memberships ended. Its row and address stay. General edits preserve its status unless the editor explicitly reactivates it.
- **Calls to action**: up to three buttons on a team page, one of them primary.
- **Early-entry grant**: a person may enter on a date, for a project of the team.

## Triggers

- **The Coordinators team** holds everyone who has the coordinator role on an active department and signed the documents that coordinators must sign.

## Architecture

**Owning services:** `TeamService` (all team rules, behind `CachingTeamService`), `TeamPageService` (directory, team page, tree, My Teams, visibility), `SystemTeamSyncJob` (system teams), `TeamMessageOptionsProvider` (who may send as which team)
**Owned tables:** `teams`, `team_members`, `team_join_requests`, `team_join_request_state_history`, `team_early_entry_grants`, and two waiting to be dropped: `team_role_definitions`, `team_role_assignments`
**Files:** `uploads/teams/{teamId}/`, the page images; no table lists them
**Caching:** all teams and members in memory, cleared on every write. Pending requests and early-entry grants are read live.

| Public interface | For |
|---|---|
| `ITeamService` | Reading teams, members and coordinators; most sections |
| `ITeamWrite` | Google (group address), Users (account deletion), Development |
| `ISystemTeamSync` | Asking for a system-team sync after a fact changed (Camps, Google, Onboarding, Development) |
| `ITeamSeeding` | Dev personas and tests |
| `ITeamShiftsParts`, `ITeamTasksPart` | Shifts and Tasks implement these to fill their place on the team page |
| `HumansTeamControllerBase` | Shifts' pages under a team |

What the code does on purpose, and a change could easily break:

- **The rules are checked in `TeamService`, not only in the controllers.** It reads the caller itself and refuses a system job, because every write records a person.
- **A membership and its Google event are saved in one transaction.** Otherwise a join could be lost to Google.
- **`TeamMember.Role` is an hourly copy.** `Team.Manage` comes from Roles through Permissions and changes at once. Sending as the team, coordinator notices and what other sections show coordinators read the copy, so they follow at the next sync.
- **Volunteers does not look at the Consent Admin's clear or flag.** Only a rejection keeps someone out.
- **A deactivated team still claims its Google Group, with nobody in it.** That is what empties the group and keeps it empty.
- **Early-entry grants never guess their event from a date.** Old grants without an event stay visible with a warning until someone picks one.
- **Teams skips the group and files of the old Board, Asociados and Colaboradors teams.** Governance claims them, and two claims would stop the sync.
- **The old role tables are still erased, exported and merged** until they are dropped.
- **An inactive team keeps its address (slug).** The route words in `TeamService.ReservedTeamSlugs` can't be one.
- **A message already queued is never offered for sending again**, even if its audit entry failed.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- [Planning through MCP](features/department-planning-mcp.md): the agent tools and their checks
