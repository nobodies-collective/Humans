# Stepping down, role check-in and event start checklist: design

**Status: proposed, nothing built.** Worked out by Cupcake and Claude on 22–28 Dec 2026, checked against `main` at `77c069d5f`. The community rules behind it are Part 1 (sections 2, 3.1 and 4) and Part 2 (1.3) of "How the community runs itself"; Cupcake confirms the core tasks of a department are decided. Items under [Needs Peter](#needs-peter) are not agreed.

## What it does

**Any time:** anyone can step down from a role they hold without leaving the team, and is walked through a handover. Today they can only leave the whole team, which drops every role at once, or ask someone else to unassign them.

**At the start of an event:** every team coordinator is asked on their dashboard: **are you staying on?**

- A **department** coordinator who says yes sees what the role involves, can hand parts of it to someone else, and then gets a short team checklist to finish before ticket sales.
- A **sub-team** coordinator gets only the yes/no. The community set the core roles for departments, and the department can carry them for its sub-teams.
- Anyone who says no steps down, with the same handover.
- Recruitment & Relations (R&R) sees who said yes, who said no and who has not answered.

The check-in is a guide. It never blocks ticket sales.

## Words

| Word | Meaning |
|---|---|
| **Stepping down** | Giving up one role yourself, and staying on the team |
| **Handover** | What someone stepping down leaves for whoever comes next: a note, and a conversation when there is a new person |
| **Role check-in** | The question to coordinators at the start of an event, one per event. Not a ticket check-in (that is an admission) |
| **Department** | A team with no parent team. A **sub-team** has one |
| **Core role** | One of the parts of coordination a department can split off: Recruitment, Contact point, Reporter, Meeting organiser |
| **Step** | One line of a department's checklist |

## Stepping down

### The form

**Step down** is on the role's page, for every role you hold, and behind "No" in the check-in.

- **When do you want to stop?** Today, or a date up to two months away. Two weeks is filled in.
- **Anyone you'd suggest?** (optional): a human search. The form says the person has not been asked and is not told.

You keep the role and its access until that day, and can change your mind until then. On that day the role is freed, whether or not the handover is done: people do vanish, and access should end when the role does. The handover stays open.

An email goes out as soon as someone steps down, not on the day the role ends, so there is time to find someone:

| Role | Who gets the email |
|---|---|
| Ordinary role | The team's coordinators. If it has none, the nearest parent team's; if there are none either, RolesAdmin |
| Coordinator role | RolesAdmin, who can assign the next one, and the team's other coordinators, who can't but need to know |
| Coordinator role, from phase 2 | Also R&R (holders of `Roles.CheckIn`), who help find someone |

The person stepping down is left out, and nobody gets it twice. **Leave team** sends the same emails. An empty role already shows as open on `/Roles`.

### The handover

It has two parts. The first always happens, the second only when there is somebody to hand over to.

**1. The note.** Its page asks four short questions: what is in progress, where things are kept, who to talk to, and what you wish you had known. It says not to put passwords or confidential cases in it. It suggests putting work that still has to be done on the team's tasks page.

**2. The conversation.** Who it is with depends on the role:

| Situation | What happens |
|---|---|
| Someone else also holds the role | They are asked to read the note and talk to you |
| Nobody else does | The note waits. The first person given the role becomes the new person, days or months later |

When there is a new person, both get an email and a dashboard item that links to the other's profile and the note. Either of them presses **We've talked**, and the handover is complete.

### The dashboard reminder

| Whose dashboard | Item | Goes when |
|---|---|---|
| Person stepping down | "Write your handover for Contact point, Power" | The note is marked finished, or **Nothing to hand over** is pressed |
| Person stepping down | "Bo is taking over Contact point. Have a handover chat" | Either presses **We've talked**, or you press **I can't** |
| New person, or whoever still holds the role | "Read Ana's handover and have a chat" | They press **We've talked** or **I've read it** |

Neither side can switch an item off without choosing one of these. While nobody has taken the role, the person who left sees nothing: their note is done and there is nothing they can do. Emails remind about an unwritten note after 7 and 14 days. After that, the team's coordinators see it as missing on the role's page, and they or RolesAdmin can close it if the person can't be reached.

To let the new person start before the old one stops, a manager adds a slot to the role; no special case is built.

### Leaving the team, or being unassigned

- **Leave team** frees the roles at once, as today, and opens a handover for each one.
- Being unassigned or removed by somebody else opens none. That may follow a conflict or a long silence, and a nagging reminder would be wrong.
- Deleting an account opens none.

### Why not a task

Creating a task for each handover was considered. A task belongs to the team, so anyone could claim it, it would be listed for everyone, and it could not wait for a person who does not exist yet. Roles would also have to write into Tasks, while Tasks reads from Roles for the checklist, which closes a cycle. The handover is a small record in Roles, and the two dashboard items do the reminding. Real leftover work does belong in Tasks, and the note's page links there.

## The flow at the start of an event

### 1. Starting

1. An admin makes the new event active. Shift browsing starts closed for a new event; it stays closed.
2. An admin copies an earlier event's rotas on `/Shifts/Admin/Copy`. This exists already: copies start hidden and each team's coordinators get a notice.
3. RolesAdmin opens the role check-in for the active event. One per event.

Step 3 does not wait for step 2: the check-in can go out first, and the shifts step appears once a department has rotas.

Asked: everyone holding a coordinator role on an active team when the check-in opens. Someone given the role later is not asked: they just took it on.

### 2. The dashboard item

One "Things to do" item per coordinator role:

> **You're a coordinator of Power. Are you staying on for Elsewhere 2027?**  [Yes] [No] [More info]

| | Yes | No | More info |
|---|---|---|---|
| Department | Opens the check-in page | Opens the step-down form | Opens the check-in page |
| Sub-team | Saved at once, item gone | Opens the step-down form | Not shown |

After a department's yes, the item becomes the team checklist with a progress bar. Leaving halfway loses nothing: every choice saves when made. The item goes when all steps are done or the check-in is closed.

### 3. The check-in page (departments)

**What stays with you.** Coordination: every task has someone on it. You confirm who takes tasks, spot gaps, release people who stepped back, and check in with people.

**What the role is not.** You don't set the department's direction: that comes from the people doing the work. You can't remove someone from a role on your own, except for inactivity. Ideally two people share the role.

**What you can hand over.** One row each, with who holds it now:

| Core role | Text on the page |
|---|---|
| Recruitment | Tasks are clearly described and advertised, and someone looks for people when nobody steps forward |
| Contact point | Answers messages and requests, and is listed on the team's page |
| Reporter | Keeps milestones up to date and says early when something is falling behind |
| Meeting organiser | Sets the agenda, finds a date and shares the notes |

Panel representative is left out until the community decides how panels work.

Each row offers:

- **I'll do this.** Stays with the coordinators for this event.
- **Someone else should.** Creates the role on the team in one click, one slot, public, with the standard text and **no permissions**. The coordinator can put in someone who has agreed. Left empty, it shows on `/Roles` as open, and the page says it is still yours until someone takes it.
- **We already have this role.** Links an existing role of the team, whatever its name.

The choices belong to the team, so two coordinators see and change the same ones. Then: **Yes, I'm staying on**. No endorsement is asked for again.

### 4. Saying no

"No" opens the step-down form, the same for departments and sub-teams. Everything after it is a normal step-down. Changing their mind before the date also changes the answer back.

### 5. No answer

Reminder emails after 7, 14 and 21 days, fixed for now. After 30 days the overview marks the person "check in personally". **Silence never frees a role by itself**; RolesAdmin does it by hand, with the existing unassign, once R&R has tried to reach them.

### 6. The overview

`/Roles/Admin/CheckIn`, in the admin Roles group, English only. Per department with its sub-teams under it: each coordinator's answer, days since asked, handover (missing, written, waiting for someone, complete), suggestion, checklist progress. At the top: teams with no coordinator (or about to have none), then no answer after 30 days. Teams without a coordinator role in Roles are listed too, so none is missed silently.

## The checklist

Same for every department. Every step is worked out from what is already there, so nobody has to tick a box and nothing extra is stored:

| Step | Done when | Section |
|---|---|---|
| Coordinators have answered | Everyone asked in this department has said yes or no | Roles |
| Core roles covered | Each of the four is kept, created or linked | Roles |
| Shifts published | Every rota of the department and its sub-teams for the event is visible. Shows "5 of 6 published". Not shown without rotas | Shifts |
| First tasks added | The department has at least one task for the event | Tasks |

Publishing uses the existing show/hide switch on `/Teams/{slug}/Shifts`. A rota kept hidden on purpose leaves its step open; the checklist is a guide, so that is fine. Humans see no shifts until shift browsing opens.

## How it is built

### Who owns what

No new section and no orchestrator. Roles owns stepping down, handovers, the check-in, the core roles and the checklist page.

Roles must not reference Shifts or Tasks (Shifts already references Roles). They contribute a step, implemented on their `Section`:

```csharp
// Humans.Roles.Contracts
public interface ISectionEventStartSteps : ISectionContribution
{
    /// None when the step does not apply to this owner and event.
    ValueTask<IEnumerable<EventStartStep>> StepsAsync(IServiceProvider services, Owner owner, Guid eventId, CancellationToken ct = default);
}
public sealed record EventStartStep(string Key, string Title, string Description, string Url, bool IsDone, int Weight);
```

Roles names no contributor. New project references: Roles → Settings, Roles → Email, Tasks → Roles. None closes a cycle.

### Data

All in Roles. Shifts and Tasks need no schema change.

| Table | Columns |
|---|---|
| `role_handovers` | id, role id, user id, started at, stops on, freed at, note, note finished at, suggested user id, new person's user id, completed at |
| `role_check_ins` | id, event id, opened at/by, closed at, reminders sent |
| `role_check_in_answers` | id, event id, role id, user id, staying, answered at |
| `role_core_choices` | id, event id, owner kind, owner id, core role, kept by, kept at. Only "I'll do this"; a created or linked role speaks for itself |
| `role_definitions` | new nullable `core role`, stored as a string |

The service keeps to one check-in per event, one answer per person per role and event, one open handover per person per role, and one role per core role on an owner. The database is not relied on for it.

People asked are worked out from current holders and when they were assigned, so nothing is stored for someone who has not answered. A core role's standard text comes from `RolesResource` and shows in the reader's language; the team's own description shows under it.

### Permission checks

Services read the caller from `ICurrentUserContext` and check permission themselves; no method takes an acting user's id. Controllers keep a policy as a cheap gate only.

Two existing rules in Roles stop someone from stepping down:

- giving up a role goes through the same check as managing it, so a holder can't unassign themselves, and a coordinator can't even empty their own coordinator role;
- unassign refuses the system caller, which the daily job is.

So Roles gets an internal step-down path that only ever touches the caller's own role. The job then frees the roles whose date has come, and nothing else.

Leaving a team and deleting an account both reach Roles through `IRoleWrite.RemoveAsync` with the person as actor, so it can't tell them apart. It gains an optional parameter, set by **Leave team**, that opens the handovers.

### Dashboard

`ThingsToDoEntry` carries one link today. It gains an optional list of actions (`Text`, `Href`, `IsPost`); the existing single action keeps working. `IsPost` renders an antiforgery form, for the sub-team's one-click yes and for buttons such as **We've talked**.

### Routes

`{key}` takes the team's slug or its id. The admin page has its own controller.

| Route | Who |
|---|---|
| `GET/POST /Roles/{kind}/{key}/{slug}/StepDown` | Holders of the role, for themselves |
| `GET /Roles/{kind}/{key}/{slug}/Handover/{id}` | See who may read a note, below |
| `POST` to the same, to write, finish, decline, confirm or close | The person stepping down, the new person, or whoever manages the role, each only for their own buttons |
| `GET/POST /Roles/CheckIn/{kind}/{key}` | Holders of that owner's coordinator role, for themselves |
| `POST /Roles/CheckIn/{kind}/{key}/Core` | Holders of the department's coordinator role |
| `GET /Roles/Admin/CheckIn` | The new system-wide permission `Roles.CheckIn`; RolesAdmin and Admin hold it |
| `POST /Roles/Admin/CheckIn/Open`, `/Close` | RolesAdmin, Admin |

### Job

`roles-daily`, contributed through `ISectionJobs`: frees roles whose stop date has come, and sends due handover and check-in reminders. Permissions end at once, the role's Google group is synced, and Teams' hourly sync updates the Coordinators team. The audit trail names the job.

## Rules to test

- Anyone can step down from a role they hold, coordinator role included, and from nobody else's.
- Stepping down frees only that role, on its date, once. Cancelling before the date keeps it.
- The role is freed on its date even when the note is missing, and the reminder stays.
- The person who left can still open and finish their own handover after losing the role, and gains no other access by it.
- The first person given an empty role becomes the new person in the waiting handover; both are told once.
- The step-down email reaches the people in the table above, once each, never the person stepping down; a team without coordinators falls back to its parent, then to RolesAdmin.
- Leave team opens a handover per role. Being unassigned, being removed and deleting an account open none.
- A handover note is readable by its author, the role's holders, whoever manages the role and holders of `Roles.CheckIn`. A suggestion only by its author, whoever can fill the role and holders of `Roles.CheckIn`.
- A coordinator can answer only for themselves, and only for a role they hold.
- A sub-team coordinator is never shown core roles, and cannot post a choice for one.
- One click never grants a permission: a created core role has an empty permission list.
- Linking refuses the coordinator role, a role of another team, and a role already linked as something else.
- No answer never frees a role, however long it lasts.
- A no opens a step-down; changing to yes before its date cancels it.
- Someone without `Roles.CheckIn` cannot open the overview; holding it does not allow opening, closing or unassigning.
- Closing the check-in removes its dashboard items; stop dates and handovers carry on.

## Every surface

- **Languages:** dashboard items, step-down form, handover page, check-in page, core role texts, step titles and emails in all seven. The overview is an admin page, English only. The emails join the gallery at `/Email/EmailPreview`.
- **Audit:** stepping down, cancelling it, automatic freeing, handover note finished, declined, completed or closed by someone else; check-in open, close, answer, change of answer; core choice.
- **GDPR:** export covers a person's answers, their handovers with notes and who they suggested, handovers where they are the new person, and that they were suggested. Erasure deletes their answers and handovers, notes included, and clears them as new person or suggestion. Merge moves answers and handovers to the survivor, keeping the latest answer. "Kept by" only records who clicked for the team, so it is not exported.
- **Demo:** Roles has no demo story yet. It gets one (replacing its `NoDemoStory`), with a missing note, a written note waiting for someone, a handover chat to have, a department halfway through its checklist, and a silent coordinator.
- **Docs:** `Roles.md` with its data-access and authorization files, `Shifts.md`, `Tasks.md`, feature specs `stepping-down.md` and `role-check-in.md` in `Humans.Roles/Docs/features/`, and the words above in `CONTEXT.md`.
- **Look:** the new pages go through the `design-page` and `screen-review` skills, desktop and phone.

## Build order

Phase 1 is useful by itself, so it is its own PR and can ship first. Phases 2 to 4 share one branch and PR, with a commit series each. Ticket sales are expected in January, so if time runs out that PR can go in after phase 3.

1. **Step down:** the form, handover note and conversation, dashboard items, emails, freeing on the date, Leave team.
2. **Check-in:** question, yes, no through step-down, reminders, overview.
3. **Core roles:** the check-in page's hand-over rows, one-click create and link.
4. **Checklist:** the step interface, the two Roles steps, then the Shifts and Tasks steps.

**Before phase 2 ships:** every department's coordinators must be in Roles. Neither stepping down nor the check-in reads the old team roles, so `teams.move-roles` (`/Debug/Backfills`) has to be finished in production.

## Not in this version

Asking holders of other roles. An admin-edited list of core roles. Panel representative. Asking a suggested person in the app, and endorsements. A shadowing period before a role changes hands. Copying tasks between events. Team-made checklist steps.

## Needs Peter

1. **People may step down from their own roles.** Today only someone who manages the role can take you out of it, and only Admin or RolesAdmin for a coordinator role. This lets every holder give up their own role, never anybody else's. Needed for phase 1.
2. **Who in R&R may see the overview.** By the community's rules R&R follows up but can't remove anyone, so RolesAdmin is too much. This grants whoever holds `Roles.CheckIn` read access to every coordinator's answer and every handover note and suggestion. Admin ticks it onto a system role on Auth's role permissions page. Proposal: put it on an existing role R&R already holds, or add a small one if none fits. They would also be emailed when a coordinator steps down. Permissions has no read today for who holds a system-wide permission, so that email needs one, or the role named directly.
3. **New public surface:** `ISectionEventStartSteps` with its record, the `Roles.CheckIn` key, the actions list on `ThingsToDoEntry` (phase 1), and the optional parameter on `IRoleWrite.RemoveAsync` (phase 1). Rejected: Roles reading Shifts and Tasks directly (Shifts already references Roles, so it closes a cycle), and one dashboard item per section (the checklist would not be one list).
