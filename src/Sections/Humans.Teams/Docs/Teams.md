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

**Deliberate choices.** One level of nesting only. System teams are computed, never edited. Hidden teams exist for privacy-sensitive groups and are invisible to everyone but Admin, Board and TeamsAdmin, in search too. Google resources belong to Google; Teams only says who should have access.

**Out of scope.** Shift rotas (Shifts), Google resource administration (Google), the early-entry roster itself (EarlyEntry), tier applications and the governance bodies (Governance).

## Invariants

**Structure**

- **Teams-1.** A sub-team sits under one department, and nothing sits under a sub-team.
- **Teams-2.** Members of a sub-team count as members of its department on the team page and for Google access, but not for required documents.
- **Teams-3.** Nobody adds, removes, joins or leaves a system team by hand.

**Joining and leaving**

- **Teams-4.** An open team takes a member at once; a team that requires approval takes them only through an approved request, or when someone who manages the team adds them.
- **Teams-5.** A person has at most one pending request per team.
- **Teams-6.** Rejecting a request needs a reason.
- **Teams-7.** Nobody can join an inactive team or ask to join it.
- **Teams-8.** Someone who leaves a team, or is removed from it, holds no role on it either.
- **Teams-9.** Ended memberships are kept, unless an Admin erases a deactivated team's members.

**Who sees what**

- **Teams-10.** Only Admin, Board and Teams Admin see a hidden team anywhere; its members see their own membership only on their own profile, though its coordinators can open its management pages.
- **Teams-11.** An anonymous visitor sees departments with a public page, their sub-teams' names in the tree, promoted sub-teams, and coordinators only where the team shows them. They never see members' email addresses.
- **Teams-12.** Only a department can have a public page.
- **Teams-22.** Only someone who manages the team sees, adds or deletes the images uploaded for its page. Anyone with an image's link can open the image itself, whoever may see the page.
- **Teams-13.** Only an Admin marks a team sensitive or removes the mark. Adding or approving someone on a sensitive team asks for confirmation.

**Early entry**

- **Teams-14.** Early entry can be granted only on a team where it is switched on, and always for one event.
- **Teams-15.** Only grants for the active event, on an active team with early entry on, give early entry.

**Send as team**

- **Teams-16.** Only a coordinator of an active team sends as that team, and only while its Google Group works, so replies reach the team. No admin role gets around this.
- **Teams-17.** Nobody sends such a message to themselves or to someone who opted out, and the sender chooses each time whether their own address is shared.

**Notes about volunteers**

- **Teams-23.** Only coordinators of a team, or of its department, read or add its notes about a volunteer. No admin role gets around this, and nobody sees notes about themselves on their own profile.
- **Teams-24.** Notes show on the profile of someone who is in the team or has a pending request to join it.
- **Teams-25.** A note belongs to one team and the event active when it was written, and shows only while that event is active. Nobody edits or deletes a note.

**Records and personal data**

- **Teams-18.** Memberships changed by hand or by the system-team sync, team pages, early entry, the sensitive mark, and every message sent as a team are audited.
- **Teams-19.** The personal-data export contains a person's memberships, their own join requests with notes and history, their early-entry grants, and coordinators' notes about them without the author.
- **Teams-20.** Erasing a person ends their memberships and deletes their join requests, early-entry grants and coordinators' notes about them.
- **Teams-21.** Erasing a deactivated team's members adds one audit entry with the count and no names; earlier audit entries stay.

## Actors & Roles

| Actor | May |
|-------|-----|
| Anyone, signed in or not | Browse the directory and the tree, read public team pages |
| Member | See team pages, join or ask to join, leave, withdraw a request, see their own teams |
| Coordinator (holds `Team.Manage` on a department) | Manage members, requests, the team page and early entry of the department and its sub-teams; send as their team; keep notes about its volunteers |
| Sub-team Manager (holds it on a sub-team) | The same, for that sub-team only |
| Early Entry Admin | Manage early entry on any team where it is on |
| Teams Admin | Everything a coordinator may on every team, except sending as it; create teams and change their settings |
| Board | Read the summary, every team's settings and members, hidden teams, and the roster with legal names |
| Admin | Everything a Teams Admin may, plus: deactivate a team, erase a deactivated team's members, set the sensitive mark |

A team's named roles are managed in [Roles](../../Humans.Roles/Docs/Roles.md), its files and groups in [Google](../../Humans.Google/Docs/Google.md).

## Negative Access Rules

- Coordinators and Sub-team Managers **cannot** create or deactivate teams, or change a team's name, approval, parent, group address or marks.
- A Sub-team Manager **cannot** manage the department, its other sub-teams or any Google resources.
- Board **cannot** change anything in Teams.
- A Teams Admin **cannot** use Deactivate or Erase members, set the sensitive mark, or open the roster with legal names. The Teams Admin role alone does not grant management of named roles; [Roles](../../Humans.Roles/Docs/Roles.md) owns that access.
- An Early Entry Admin **cannot** do anything else on a team.
- A signed-in person without a profile **cannot** see more than an anonymous visitor, except every department in the tree.

## Concepts

- **Department**: a team without a parent. **Sub-team**: a team under a department.
- **System team**: a team whose members are computed: Volunteers, Coordinators, Barrio Leads. The old Board, Asociados and Colaboradors teams are inactive; Governance keeps those bodies.
- **Coordinator**: holds the coordinator role on a department. **Sub-team Manager**: holds it on a sub-team, and is not in the Coordinators team.
- **Hidden team**: left out everywhere for ordinary members. **Sensitive team**: asks for confirmation before it gains a member. **Promoted sub-team**: also listed in the directory.
- **Deactivated team**: made inactive by an Admin, with its memberships ended. Its row and address stay.
- **Calls to action**: up to three buttons on a team page, one of them primary.
- **Early-entry grant**: a person may enter on a date, for a project of the team.

## Triggers

- When someone asks to join, the team's coordinators get a notice. A sub-team's request also reaches the department's coordinators.
- When a request is approved or someone is added, they get an email and an inbox notice, and their Google access is queued. Being added to a hidden team sends nothing. A rejected request gives an inbox notice.
- When someone is added directly, their pending request is approved with it.
- When someone is removed, they get an inbox notice. Google takes their Drive access away at the next daily reconciliation.
- When a department's coordinator leaves it, the Coordinators team follows at once. A coordinator picked or dropped in Roles is followed by the next hourly sync.
- Every hour the system teams are recomputed:
  - Volunteers: name filled in, required documents signed, not suspended, and not rejected by the Consent Admin.
  - Coordinators: hold the coordinator role on an active department and signed what it requires.
  - Barrio Leads: lead an active camp.
- When an Admin deactivates a team, every membership ends with an audit entry, the roles on it are emptied and its Google Group empties. A team with active sub-teams can't be deactivated.
- When a Teams Admin clears Active in a team's settings, the team becomes inactive but keeps its members and roles.
- When a team gets a group address that something else in Humans already uses, it is saved with a warning, and Google stops syncing that group until one user is left. Another team's address is refused.
- When accounts merge, memberships, requests, early-entry grants and notes about the person move to the surviving account. If both have a request pending for the same team, the archived account's is dropped.

## Architecture

**Owning services:** `TeamService` (all team rules, behind `CachingTeamService`), `TeamPageService` (directory, team page, tree, My Teams, visibility), `SystemTeamSyncJob` (system teams), `TeamMessageOptionsProvider` (who may send as which team), `VolunteerNoteService` (coordinators' notes)
**Owned tables:** `teams`, `team_members`, `team_join_requests`, `team_join_request_state_history`, `team_early_entry_grants`, `team_volunteer_notes`, and two waiting to be dropped: `team_role_definitions`, `team_role_assignments`
**Files:** `uploads/teams/{teamId}/`, the page images; no table lists them
**Caching:** all teams and members in memory, cleared on every write. Pending requests, early-entry grants and volunteer notes are read live.

| Public interface | For |
|---|---|
| `ITeamService` | Reading teams, members and coordinators; most sections |
| `ITeamWrite` | Google (group address), Users (account deletion), Development |
| `ISystemTeamSync` | Asking for a system-team sync after a fact changed (Camps, Google, Onboarding, Development) |
| `ITeamSeeding` | Demo and test data |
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
