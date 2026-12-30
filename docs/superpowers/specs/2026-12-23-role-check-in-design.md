# Stepping down, standard roles and the staying-on question: design

**Status: part 1 is built on this branch and described in [stepping-down.md](../../../src/Sections/Humans.Roles/Docs/features/stepping-down.md), waiting for Peter's yes. Parts 2 and 3 are proposed.** Worked out by Cupcake and Claude from 22 Dec 2026, and revised on 30 Dec after Peter's review.

## Why

Coordinators have always had responsibilities nobody wrote down. Once they are written down and the only answers are yes or no to all of them, more people will say no. So a coordinator can keep part of the job and ask for help with the rest, without having to work out how roles are built.

Other burns use Humans too, and organise themselves differently. What the responsibilities are is therefore each organisation's own data, never text or names in the code.

Three parts, each its own PR and useful without the next:

1. **Step down**: give up a role without leaving the team, and leave a note for the next person.
2. **Standard roles**: the organisation describes the roles its teams share, and coordinators split them off or merge them back.
3. **The staying-on question**: once per event, coordinators check that their roles are still right.

If ticket sales come close, 3 can ship before 2.

## Words

| Word | Meaning |
|---|---|
| **Stepping down** | Giving up one role yourself, and staying on the team |
| **Leaving note** | What someone stepping down writes for whoever comes next |
| **Standard role** | A role the organisation describes once, for all its teams |
| **Split off** | Making a standard role its own role on a team, instead of part of coordinating |
| **Merge back** | Ending that role, so it is part of coordinating again |
| **Staying-on question** | The yearly question to coordinators. Not a "check-in", and a leaving note is not a "handover": both words are taken |

## 1. Step down

Built, for team roles only. Decisions worth knowing:

- The next person is not stored: it is whoever else holds the role. So there is nothing about them to export or clear.
- Both people are emailed when the first new person takes the role after the note is finished. If that person leaves and the role is filled again while the note is still open, the new one is told too.
- **Leave team** with several roles sends one email per role: the people who can fill them differ.
- It is a record in Roles, not a task. Anyone could claim a task, and it can't wait for a person who does not exist yet.

**Camps are out of scope.** Camp Lead and camp season roles live in Roles too, and the same code can serve them later. First decide what happens when the only lead wants to go: working groups refuse until a replacement is named, which would suit camps, whose leads can appoint each other. It does not suit teams, where only an Admin or Roles Admin appoints a coordinator.

## 2. Standard roles

### The list

Each organisation keeps its own: name, description, estimated hours, whether it is only for departments, and its order. It starts empty, and with an empty list nothing below shows. One entry can describe the coordinator role itself; its description shows on every coordinator role.

Ours would hold Coordinator, Recruitment, Contact point, Reporter and Meeting organiser, with the texts the community agreed, all for departments. They are typed in, not shipped.

A standard role carries no permissions. A coordinator ticks what the job needs on the role itself, as today.

### On the team's roles page

`/Roles/{kind}/{key}`, at any time of year, for whoever manages the team's roles. Every standard role that applies is in one of two states:

| State | Shows | Button |
|---|---|---|
| Part of coordinating | Name and description | **Split off** |
| Its own role | Who holds it, or that it is open | **Merge back**, when it is empty or only coordinators of the team hold it |

- **Split off** creates a role through the existing create, public, with one slot and no permissions, linked to the standard role.
- **Link** does the same for a role the team already has. Its name, people, permissions, email address and own description stay. From then on it is no different from one that was split off, and nothing records which it was.
- A linked role shows the standard description, always the current one, with the team's own description below it. The standard text is never copied onto the role.
- The role's edit form has the choice "Standard role", with "none" to undo a wrong link. The standard role is then part of coordinating again.
- **Merge back** deletes the role through the existing delete, whichever way it was linked. It asks first, because the role's own description, permissions and email address go with it. When somebody else holds it, they step down or are unassigned first. Deleting a role deletes its leaving notes, so when one is still waiting, the page shows it and asks first.
- An open role stays the coordinators' job until someone takes it, and the page says so.

### Data

- A table `standard_roles` with the fields above.
- A nullable `StandardRoleId` on `role_definitions`. Without it a renamed role could not be recognised, and matching by name is a guess.

Removing a standard role leaves the teams' roles in place as ordinary ones.

## 3. The staying-on question

Asked once per event, started by RolesAdmin when the new event is active. Asked: everyone who then holds a team's coordinator role. Answering needs no permission.

A dashboard item and an email link to the team's roles page, which shows the question on top:

- **Yes, I'm staying**: one click and the item goes. Looking at the roles comes after it and is never required, so the answer can't get stuck on them.
- **Step down**: part 1.

Before answering, a coordinator can split off, merge back or fill roles on that same page. A sub-team's page shows only the standard roles that apply to sub-teams, for us none, so there it is just the question.

Reminders after 7, 14 and 21 days. **No answer never frees a role.**

The overview is behind `RolesPolicies.Read` (RolesAdmin, Board, Admin): who stays, who steps down, who has not answered, and teams without a coordinator.

Data: when it was started for which event, and who confirmed which role when.

## Left out

- **A checklist before ticket sales**, and the interface between sections it needed. Shifts can show its own "5 of 6 rotas published" item if it is missed.
- A permission of its own for the overview, and emails to its holders.
- Buttons on dashboard items. The items link to the page that has them.
- Asking a suggested person in the app, and holders of other roles.

## Needs Peter

1. **May people step down from their own role, the coordinator role included?** Part 1 waits for this. Today they can already leave the whole team, which drops every role at once with no note and tells nobody. This lets them give up less, and tells whoever can fill the role. New public surface: `IRoleWrite.LeaveAsync`, so Teams can say that someone left by themselves.
2. **Is the shape of part 2 right?** It adds one table and one nullable column. Creating the same roles for every department through MCP needs neither, but puts empty roles on the board where the coordinator is happy to do the work, and the coordinator is not offered the choice.
3. **Who keeps the list of standard roles?** Recruitment & Relations should, but RolesAdmin can also appoint and remove coordinators, which is more than they need. Either a narrow permission, `Roles.Manage` for the list only, or RolesAdmin makes the edits for them.
