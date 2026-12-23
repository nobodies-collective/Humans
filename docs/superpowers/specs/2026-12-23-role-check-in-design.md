# Role check-in and event start checklist: design

**Status: proposed, nothing built.** Worked out by Cupcake and Claude on 22–28 Dec 2026, checked against `main` at `77c069d5f`. The community rules behind it are Part 1 (sections 2, 3.1 and 4) and Part 2 (1.3) of "How the community runs itself"; Cupcake confirms the core tasks of a department are decided. Items under [Needs Peter](#needs-peter) are not agreed.

## What it does

When a new event starts, every team coordinator is asked on their dashboard: **are you staying on?**

- A **department** coordinator who says yes sees what the role involves, can hand parts of it to someone else, and then gets a short team checklist to finish before ticket sales.
- A **sub-team** coordinator gets only the yes/no. The community set the core roles for departments, and the department can carry them for its sub-teams.
- Anyone who says no is asked for a handover note and may suggest a replacement.
- Recruitment & Relations (R&R) sees who said yes, who said no and who has not answered.

It is a guide. It never blocks ticket sales.

## Words

| Word | Meaning |
|---|---|
| **Role check-in** | The question to coordinators at the start of an event, one per event. Not a ticket check-in (that is an admission) |
| **Department** | A team with no parent team. A **sub-team** has one |
| **Core role** | One of the parts of coordination a department can split off: Recruitment, Contact point, Reporter, Meeting organiser |
| **Step** | One line of a department's checklist |

## The flow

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
| Department | Opens the check-in page | Opens the short "No" form | Opens the check-in page |
| Sub-team | Saved at once, item gone | Opens the short "No" form | Not shown |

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

A small form, the same for departments and sub-teams:

- **Handover note** (optional): what the next person should know.
- **Anyone you'd suggest?** (optional): a human search. The form says the person has not been asked and is not told.
- **When do you want to stop?** Default two weeks from now, at most two months.

They keep the role, and its access, until that day or until they press **Handover finished**. Then the role is freed. Until then they can change their mind. The next coordinator sees the note on the role's page.

### 5. No answer

Reminder emails after 7, 14 and 21 days, fixed for now. After 30 days the overview marks the person "check in personally". **Silence never frees a role by itself**; RolesAdmin does it by hand, with the existing unassign, once R&R has tried to reach them.

### 6. The overview

`/Roles/Admin/CheckIn`, in the admin Roles group, English only. Per department with its sub-teams under it: each coordinator's answer, days since asked, handover note, suggestion, checklist progress. At the top: teams with no coordinator (or about to have none), then no answer after 30 days. Teams without a coordinator role in Roles are listed too, so none is missed silently.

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

No new section and no orchestrator. Roles owns the check-in, the core roles and the checklist page.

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
| `role_check_ins` | id, event id, opened at/by, closed at, reminders sent |
| `role_check_in_answers` | id, event id, role id, user id, staying, answered at, handover note, suggested user id, stops on, freed at |
| `role_core_choices` | id, event id, owner kind, owner id, core role, kept by, kept at. Only "I'll do this"; a created or linked role speaks for itself |
| `role_definitions` | new nullable `core role`, stored as a string |

The service keeps to one check-in per event, one answer per person per role and event, and one role per core role on an owner. The database is not relied on for it.

People asked are worked out from current holders and when they were assigned, so nothing is stored for someone who has not answered. A core role's standard text comes from `RolesResource` and shows in the reader's language; the team's own description shows under it.

### Permission checks

Services read the caller from `ICurrentUserContext` and check permission themselves; no method takes an acting user's id. Controllers keep a policy as a cheap gate only.

Two existing rules in Roles stand in the way of someone leaving:

- a coordinator cannot empty a coordinator role, even their own;
- unassign refuses the system caller, which the daily job is.

`IRoleWrite.RemoveAsync` does not fit: it takes the person out of every role on the team. So Roles gets one new internal method that frees one role for someone who said no, called by **Handover finished** (the person themselves) and by the job. It never frees anyone who did not say no.

### Dashboard

`ThingsToDoEntry` carries one link today. It gains an optional list of actions (`Text`, `Href`, `IsPost`); the existing single action keeps working. `IsPost` renders an antiforgery form, for the sub-team's one-click yes.

### Routes

`{key}` takes the team's slug or its id. The admin page has its own controller.

| Route | Who |
|---|---|
| `GET/POST /Roles/CheckIn/{kind}/{key}` | Holders of that owner's coordinator role, for themselves |
| `POST /Roles/CheckIn/{kind}/{key}/Core` | Holders of the department's coordinator role |
| `POST /Roles/CheckIn/{kind}/{key}/HandoverFinished` | Someone who said no, for themselves |
| `GET /Roles/Admin/CheckIn` | The new system-wide permission `Roles.CheckIn`; RolesAdmin and Admin hold it |
| `POST /Roles/Admin/CheckIn/Open`, `/Close` | RolesAdmin, Admin |

### Job

`roles-check-in`, daily, contributed through `ISectionJobs`: sends due reminders and frees roles whose stop date has come. Permissions end at once, the role's Google group is synced, and Teams' hourly sync updates the Coordinators team. The audit trail names the job.

## Rules to test

- A coordinator can answer only for themselves, and only for a role they hold.
- A sub-team coordinator is never shown core roles, and cannot post a choice for one.
- One click never grants a permission: a created core role has an empty permission list.
- Linking refuses the coordinator role, a role of another team, and a role already linked as something else.
- No answer never frees a role, however long it lasts.
- A no frees the role on its date, once; changing to yes before then cancels it.
- Handover notes are readable by the author, the team's coordinators and holders of `Roles.CheckIn`. Suggestions only by the author and holders of `Roles.CheckIn`.
- The job and Handover finished free only the role the person said no to, not their other roles on the team.
- Someone without `Roles.CheckIn` cannot open the overview; holding it does not allow opening, closing or unassigning.
- Closing the check-in removes every dashboard item; pending stop dates still run.

## Every surface

- **Languages:** dashboard item, both forms, core role texts, step titles and emails in all seven. The overview is an admin page, English only. The emails join the gallery at `/Email/EmailPreview`.
- **Audit:** open, close, answer, change of answer, core choice, handover finished, automatic freeing.
- **GDPR:** export covers a person's answers, notes and who they suggested, and that they were suggested themselves. Erasure deletes their answers and clears them as a suggestion. Merge moves answers to the survivor, keeping the latest. "Kept by" only records who clicked for the team, so it is not exported.
- **Demo:** Roles has no demo story yet. It gets one (replacing its `NoDemoStory`), with a department halfway through, a no with a note, and a silent coordinator.
- **Docs:** `Roles.md` with its data-access and authorization files, `Shifts.md`, `Tasks.md`, a feature spec at `Humans.Roles/Docs/features/role-check-in.md`, and the words above in `CONTEXT.md`.
- **Look:** the new pages go through the `design-page` and `screen-review` skills, desktop and phone.

## Build order

One branch and one PR, with this spec as its first commit and a commit series per phase. Ticket sales are expected in January, so if time runs out the PR can go in after phase 2.

1. **Check-in:** question, yes, no with handover, reminders, freeing, overview, dashboard actions.
2. **Core roles:** the check-in page's hand-over rows, one-click create and link.
3. **Checklist:** the step interface, the two Roles steps, then the Shifts and Tasks steps.

**Before it ships:** every department's coordinators must be in Roles. The check-in does not read the old team roles, so `teams.move-roles` (`/Debug/Backfills`) has to be finished in production.

## Not in this version

Asking holders of other roles. An admin-edited list of core roles. Panel representative. Asking a suggested person in the app, and endorsements. Copying tasks between events. Team-made checklist steps.

## Needs Peter

1. **Who in R&R may see the overview.** By the community's rules R&R follows up but can't remove anyone, so RolesAdmin is too much. This grants whoever holds `Roles.CheckIn` read access to every coordinator's answer, handover note and suggestion. Admin ticks it onto a system role on Auth's role permissions page. Proposal: put it on an existing role R&R already holds, or add a small one if none fits.
2. **A coordinator may leave their own coordinator role.** Today only Admin and RolesAdmin can empty one. This allows it only after saying no in a check-in.
3. **New public surface:** `ISectionEventStartSteps` with its record, the `Roles.CheckIn` key, and the actions list on `ThingsToDoEntry`. Rejected: Roles reading Shifts and Tasks directly (Shifts already references Roles, so it closes a cycle), and one dashboard item per section (the checklist would not be one list).
