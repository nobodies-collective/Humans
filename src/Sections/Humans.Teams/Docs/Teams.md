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

**Deliberate choices.** One level of nesting only. System teams are computed, never edited. Hidden teams exist for privacy-sensitive groups; Teams-10 says who sees them. Google resources belong to Google; Teams only says who should have access.

**Out of scope.** Shift rotas (Shifts), Google resource administration (Google), the early-entry roster itself (EarlyEntry), tier applications and the governance bodies (Governance).

## Invariants

**Structure**

- **Teams-1.** A sub-team always sits directly under one department, never under another sub-team.
- **Teams-2.** On the team page and for Google access, the members of a sub-team count as members of its department.
- **Teams-26.** Someone who counts as a department member only through a sub-team does not have to sign the department's own consent documents.
- **Teams-3.** Nobody adds, removes, joins or leaves a system team by hand.

**Joining and leaving**

- **Teams-4.** An open team takes a member at once.
- **Teams-27.** A team that requires approval takes a member only through an approved request, or when someone who manages the team adds them.
- **Teams-5.** A person has at most one pending request per team.
- **Teams-6.** Rejecting a request needs a reason.
- **Teams-7.** Nobody can join an inactive team, ask to join it or be added to it.
- **Teams-8.** Someone who leaves a team, or is removed from it, holds no role on it either.
- **Teams-9.** Ended memberships are kept, unless an Admin erases a deactivated team's members.

**Who sees what**

- **Teams-10.** Besides its own people, only Admin, Board and Teams Admin see a hidden team, with three exceptions (Teams-25).
- **Teams-23.** Members of a hidden team see their membership only on their own profile.
- **Teams-24.** Coordinators of a hidden team can open its management pages.
- **Teams-25.** Three others see a part of a hidden team: a Tasks Admin its tasks (Tasks-1), a Roles Admin its roles (Roles-9) and an Early Entry Admin its early entry (EarlyEntry-1).
- **Teams-11.** An anonymous visitor sees only departments with a public page, the names of their sub-teams in the tree, and promoted sub-teams.
- **Teams-28.** An anonymous visitor sees a team's coordinators only where the team shows them.
- **Teams-29.** An anonymous visitor never sees members' email addresses.
- **Teams-12.** Only a department can have a public page.
- **Teams-22.** Only someone who manages a team can see the list of images uploaded for its page, add an image or delete one.
- **Teams-30.** Anyone who has the link to an image uploaded for a team page can open the image, even if they may not see the page.
- **Teams-13.** Only an Admin can mark a team as sensitive or remove the mark.
- **Teams-31.** Adding or approving someone on a sensitive team asks for confirmation.

**Early entry**

- **Teams-14.** Early entry can be granted only on a team where early entry is switched on.
- **Teams-32.** Early entry on a team is always granted for one event.
- **Teams-15.** Only grants for the active event, on an active team with early entry on, give early entry.

**Send as team**

- **Teams-16.** Only a coordinator of an active team can send a message as that team, and no admin role gets around this limit.
- **Teams-33.** A coordinator can send a message as a team only while the team's Google Group works, so that replies reach the team.
- **Teams-17.** Nobody can send a message as a team to themselves or to someone who opted out of these messages.
- **Teams-34.** Someone who sends a message as a team chooses each time whether their own address is shared.

**Records and personal data**

- **Teams-18.** Every membership change, manual or automatic, every change to a team page, Early Entry or the sensitive mark, and every message sent as a team is audited.
- **Teams-19.** The personal-data export contains a person's memberships, their own join requests with notes and history, and their early-entry grants.
- **Teams-20.** Erasing a person ends their memberships and deletes their join requests and early-entry grants.
- **Teams-21.** Erasing the members of a deactivated team adds one audit entry with the number of people and no names.
- **Teams-35.** Audit entries written before the members of a deactivated team were erased stay.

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

## Negative Access Rules

- Coordinators and Sub-team Managers **cannot** create or deactivate teams, or change a team's name, approval, parent, group address or marks.
- A Sub-team Manager **cannot** manage the department, its other sub-teams or any Google resources.
- Board **cannot** change anything in Teams.
- A Teams Admin **cannot** use Deactivate or Erase members on a team.
- A Teams Admin **cannot** open a team's roster with legal names.
- A Teams Admin **cannot** manage a team's named roles through the Teams Admin role alone.
- An Early Entry Admin **cannot** do anything else on a team.
- A signed-in person without a profile **cannot** see more than an anonymous visitor, except that the team tree shows them every department that is not hidden.

## Concepts

- **Department**: a team without a parent. **Sub-team**: a team under a department.
- **System team**: a team whose members are computed: Volunteers, Coordinators, Barrio Leads. The old Board, Asociados and Colaboradors teams are inactive; Governance keeps those bodies.
- **Coordinator**: holds the coordinator role on a department. **Sub-team Manager**: holds it on a sub-team, and is not in the Coordinators team.
- **Hidden team**: left out everywhere for ordinary members. **Sensitive team**: asks for confirmation before it gains a member. **Promoted sub-team**: also listed in the directory.
- **Deactivated team**: made inactive by an Admin, with its memberships ended. Its row and address stay.
- **Calls to action**: up to three buttons on a team page, one of them primary.
- **Early-entry grant**: a person may enter on a date, for a project of the team.

## Triggers

- **Asking to join a team** sends a notice to the team's coordinators.
- **Asking to join a sub-team** also sends a notice to the coordinators of its department.
- **Joining a team through an approved request or by being added** sends the person an email and an inbox notice.
- **Being added to a hidden team** sends the person no email and no inbox notice.
- **Rejecting a request to join a team** sends the person an inbox notice.
- When someone is added directly, their pending request is approved with it.
- **Removing someone from a team** sends them an inbox notice.
- **A coordinator leaving their department** updates the Coordinators team at once.
- **Choosing or removing a coordinator in Roles** updates the Coordinators team at the next hourly sync.
- **Every hour** the members of all system teams are worked out again.
- **Someone waiting for deletion** is in no system team.
- **The Volunteers team** holds everyone whose name is filled in, who signed the required documents, is not suspended and was not rejected by the Consent Admin.
- **The Coordinators team** holds everyone who has the coordinator role on an active department and signed the documents that coordinators must sign.
- **The Barrio Leads team** holds everyone who leads an active camp.
- **An Admin deactivating a team** ends every membership with an audit entry, and empties the team's roles and its Google Group.
- **Deactivating a team that has active sub-teams** is refused.
- When a Teams Admin clears Active in a team's settings, the team becomes inactive but keeps its members and roles.
- When a team is made inactive in its settings, an audit entry says who did it.
- **Giving a team a group address that belongs to something other than a team in Humans** saves the address with a warning.
- **Giving a team the group address of another team** is refused.
- **Merging two accounts** moves team memberships, join requests and early-entry grants to the surviving account.
- **Merging two accounts that both have a pending request for the same team** drops the request of the archived account.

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
