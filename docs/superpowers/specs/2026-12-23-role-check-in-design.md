# Stepping down, standard roles and the staying-on question: design

**Status: part 1 is built and described in [stepping-down.md](../../../src/Sections/Humans.Roles/Docs/features/stepping-down.md), after Peter's review of 30 Dec. Parts 2 and 3 are proposed.** Worked out by Cupcake and Claude from 22 Dec 2026, and revised on 30 Dec after Peter's review.

## Why

Coordinators have always had responsibilities nobody wrote down. Once they are written down and the only answers are yes or no to all of them, more people will say no. So a coordinator can keep part of the job and ask for help with the rest, without having to work out how roles are built.

Other burns use Humans too, and organise themselves differently. What the responsibilities are is therefore each organisation's own data, never text or names in the code.

Three parts, each its own PR and useful without the next:

1. **Run book and step down**: write down how a role works while you have it, and give it up without leaving the team.
2. **Standard roles**: the organisation describes the roles its teams share, and coordinators split them off or merge them back.
3. **The staying-on question**: once per event, coordinators check that their roles are still right.

If ticket sales come close, 3 can ship before 2.

## Words

| Word | Meaning |
|---|---|
| **Stepping down** | Giving up one role yourself, and staying on the team |
| **Run book** | "How this role works": what whoever has the role needs to know. It belongs to the role |
| **Standard role** | A role the organisation describes once, for all its teams |
| **Split off** | Making a standard role its own role on a team, instead of part of coordinating |
| **Merge back** | Ending that role, so it is part of coordinating again |
| **Contact point** | Who the rest of the organisation, and visitors, turn to about a department |
| **Staying-on question** | The yearly question to coordinators. Not a "check-in": that word is taken |

## 1. Run book and step down

Built, for team roles only. Decisions worth knowing:

- **The text belongs to the role, not to the person leaving.** A note written on the way out reaches one successor, once, and only if it gets written. So there is no note, no waiting state and no reminder.
- **Every version is kept**, of the run book and of the public description, because several people change them over the years. Showing the differences between versions is left out.
- **Holders may change the public description**, and nothing else on the role. Their coordinators get a notification instead of having to approve it.
- **Leave team shows the roles that end with it**, and can't be blocked by them. It sends one email per role: the people who can fill them differ.
- The last day is on the assignment, and goes with it. The suggested person is only in the email.

Next, in its own PR: after the event, ask people to update the run books of the roles they hold.

**Camps are out of scope.** Camp Lead and camp season roles live in Roles too, and the same code can serve them later. First decide what happens when the only lead wants to go: working groups refuse until a replacement is named, which would suit camps, whose leads can appoint each other. It does not suit teams, where only an Admin or Roles Admin appoints a coordinator.

## 2. Standard roles

### The list

Each organisation keeps its own: name, description, estimated hours, whether it is only for departments, and its order. It starts empty, and with an empty list nothing below shows. One entry can describe the coordinator role itself; its description shows on every coordinator role.

Ours would hold Coordinator, Recruitment, Contact point, Reporter and Meeting organiser, with the texts the community agreed, all for departments. They are typed in, not shipped.

A standard role carries no permissions. A coordinator ticks what the job needs on the role itself, as today.

At most one entry can be marked **contact point**. That is what the app goes by, never the name.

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
- **Merge back** deletes the role through the existing delete, whichever way it was linked. It asks first, because the role's own description, permissions and email address go with it. When somebody else holds it, they step down or are unassigned first. Deleting a role deletes its run book and history, so when it has one, the page says so.
- An open role stays the coordinators' job until someone takes it, and the page says so.

### The contact point

Being the contact point is not a permission: it changes what the department's page shows, not what someone may do. As a permission it would also go wrong, because coordinators hold every permission and would all show as contact.

The department's page names its contact point:

| The contact point role is | The page shows |
|---|---|
| Part of coordinating | The coordinators |
| Its own role, with holders | Its holders |
| Its own role, but empty | The coordinators, and that the role is open |

Without a marked entry the page stays as it is now.

### Who gets the department's email

Its own PR, after the contact point. Today a department's address reaches every member of the department and its sub-teams. The department chooses one of:

- **Everyone**: as today, and the default.
- **The contact point**: whoever the page shows as such.
- **Chosen roles**: the holders of the roles ticked, for example contact point and recruitment.

When nobody holds the chosen roles, it goes to the coordinators, and without coordinators to everyone. Mail never goes nowhere.

The price: a department that uses its address to write to its own people loses that when it narrows it. The setting says so. The other way needs nothing new: the contact point role gets its own email address, and the department's keeps reaching everyone.

### Data

- A table `standard_roles` with the fields above, the contact point mark included.
- Roles tells Teams which role is the contact point, on `RoleInfo`. The email choice is Teams' own data, because Teams decides who is in a department's group.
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

1. **Is the shape of part 2 right?** It adds one table and one nullable column. Creating the same roles for every department through MCP needs neither, but puts empty roles on the board where the coordinator is happy to do the work, and the coordinator is not offered the choice.
2. **Who keeps the list of standard roles?** Recruitment & Relations should, but RolesAdmin can also appoint and remove coordinators, which is more than they need. Either a narrow permission, `Roles.Manage` for the list only, or RolesAdmin makes the edits for them.
3. **Who may change who gets a department's email?** Role addresses are for Admin and RolesAdmin only, because saving one changes who gets the mail. The same reason applies here, but it is the department's own choice. We would let its coordinators, with an audit entry.
4. **May visitors who are not signed in see the contact point?** Today a department chooses whether its public page shows its coordinators. We would let that same choice cover the contact point.

## Ask the departments

Do they need one address for the outside and another for all their own people? If most do, a role address for the contact point is enough and the email choice is not needed.
