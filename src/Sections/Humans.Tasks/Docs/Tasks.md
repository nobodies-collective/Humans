<!-- freshness:triggers
  src/Sections/Humans.Tasks/**
  src/Sections/Humans.Backdoor/Controllers/BackdoorTasksController.cs
  src/Sections/Humans.Backdoor/Mcp/McpToolScopeGate.cs
  src/Sections/Humans.Teams.Contracts/ITeamTasksPart.cs
  tests/Humans.Web.Tests/Architecture/McpToolBudgetTests.cs
-->
<!-- freshness:flag-on-change
  Who sees hidden tasks, who manages (Tasks.Manage on the team, inherited down; TasksAdmin/Admin everywhere; Board read-only), who may set status, and that the service checks every write against the caller.
-->

# Tasks

## Purpose

Tasks keeps a team's work with an end: build the shade structure, book the van, write the newsletter. A role is a standing responsibility and a shift is being somewhere at a time; a task is a piece of work that gets finished.

**What good looks like.** A team manager writes down what has to happen, by when, and how many people it needs. A member finds something useful to do in a minute and takes a place. Everyone can see what is late, blocked or short of people before it becomes a problem.

**Deliberate choices.** Every task belongs to a team, and the people who run that team decide about it. Members see every team's tasks unless one is hidden. "Waiting on" is shown and never enforced, because work in the field does not follow the chart. More people than places is allowed and shown, not refused.

**Out of scope.** Standing roles and team membership (Teams), being somewhere at a set time (Shifts), and the event calendar (Calendar).

What members and managers do here is in the [feature spec](features/Tasks-feature.md).

## Invariants

"Manager" means someone who holds the `Tasks.Manage` permission on the task's team or on a team above it.

### Who sees a task

- **Tasks-1.** A hidden task, and every task of a hidden team, shows only to its managers, the people on it or asking to join it, Tasks Admin, Board and Admin.
- **Tasks-2.** A task somebody cannot see appears to them only as "a hidden task" where another task waits on it, without title, status or link.
- **Tasks-3.** Only a task's managers see who has asked to join it.

### Who changes a task

- **Tasks-4.** Only a manager creates, edits, deletes, hides or links a task, or puts people on it and takes them off; moving a task to another team needs that right on both teams.
- **Tasks-5.** Someone confirmed on a task may set its status to anything except cancelled.
- **Tasks-6.** Every change to a task, its people or its links is audited under the name of the person who made it.

### The task

- **Tasks-7.** A task is created on, or moved to, an active team that is not a system team.
- **Tasks-8.** A task needs at least one place, and its due date is never before its start date.
- **Tasks-9.** A date relative to gate opening needs an event. When gate opening moves, that date moves by the same amount.
- **Tasks-10.** A blocked task says what it is blocked by.
- **Tasks-11.** A task never waits on itself, directly or through other tasks.
- **Tasks-12.** A task can be tied only to an event from Settings that has not been withdrawn.
- **Tasks-24.** A task keeps its event when that event is withdrawn later.

### Places and requests

- **Tasks-13.** A person is on a task at most once, either confirmed or asking to join.
- **Tasks-14.** Only confirmed people fill places; a request takes none.
- **Tasks-15.** Taking a place on a task that needs approval makes a request, which a manager approves or declines.
- **Tasks-16.** Members can claim a place while the task is open and has room. Managers can assign or approve people beyond capacity.
- **Tasks-17.** Approving or declining touches only a request, and taking someone off touches only a confirmed place.
- **Tasks-18.** Being on a task never makes anyone a member of its team.

### Bulk load

- **Tasks-19.** A bulk load creates every task in it or none, and reports every problem it found.
- **Tasks-20.** A bulk load is refused as a whole, with the same answer, when it names a team that does not exist or that the caller does not manage.

### Personal data

- **Tasks-21.** A data export lists the person's places and requests with their dates.
- **Tasks-22.** Erasing a person removes their places and requests; the tasks and their text stay with the team.
- **Tasks-23.** A merge moves places and requests to the surviving account, and a confirmed place wins over a request on the same task.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any member | See every task that is not hidden. Take a free place or ask to join, leave their own place, withdraw their own request |
| Confirmed on a task | Set its status, except to cancelled. See it even when hidden |
| Manager | Everything on their teams' tasks: create, edit, move, hide, cancel, delete, link, assign, and answer requests |
| Tasks Admin, Admin | A manager's rights on every team, and the overview at `/Tasks/Admin` |
| Board | See every task, hidden ones included, and the overview |

Agents use the same rights through the `tasks`, `task_mine` and `task_manage` tools; only managers are offered the last one.

## Negative Access Rules

- A member **cannot** tell a hidden task from one that does not exist: both are not found.
- Someone confirmed on a task **cannot** cancel it, edit it, or change who is on it.
- Someone who only asked to join **cannot** set the task's status.
- A member **cannot** release somebody else's place or withdraw somebody else's request.
- A manager **cannot** touch the tasks of a parent or sibling team, or open `/Tasks/Admin`.
- The Board **cannot** change any task.
- A bulk load **cannot** put people on a task or set its status, or link to a task outside the load.

## Concepts

- **Task**: a piece of work with an end, owned by a team, optionally tied to an event.
- **Place** (slot): room for one person on a task.
- **Confirmed**, **requested**: on the task, or waiting for a manager's answer.
- **Fixed date**, **relative date**: a calendar date, or a number of days from the event's gate opening day.
- **Blocked**: a status somebody sets by hand, with a note.
- **Waiting on**: shown when a task this one depends on is not finished.
- **Listed tasks**: what the lists show by default: the active event's tasks and those without an event, unfinished only.

## Triggers

- **Taking or leaving a place, a request and its answer** each write an audit entry naming the person.
- **Approving or declining** emails the person in their own language. The manager's optional reason goes only into that email and the audit entry. A failed email never undoes the answer. Deleting a task emails nobody, not even those who asked to join.
- **A waiting request** shows on Home and in the live work list of everyone who manages the team, also for finished tasks, until it is answered.
- **A bulk load** writes the same audit entries as making the tasks by hand.
- **A merge** that moves places writes an audit entry on the surviving account; erasure writes none.

## Architecture

**Owning services:** `TaskService` (every rule, permission check, write and email; shared team lookup and event choices for pages and tools)
**Owned tables:** `task_items`, `task_assignments`, `task_dependencies`
**Visibility projection:** `TasksAccess` filters assignments and redacts unseen dependencies for pages and tools.
**Caching:** none; traffic is low and all tasks are loaded per request.

| Public interface | For |
|---|---|
| `ITaskRead` | Debug's community figures: who is on a task |
| `ITaskWrite` | Backdoor's bulk load |
| `TasksPolicies`, `TasksPermissions`, `TasksSystemRoles` | The names of the read policy, the `Tasks.Manage` permission and the Tasks Admin role |

What the code does on purpose, and a change could easily break:

- **Two people can take the last place at the same moment.** Nothing locks; it shows as 5 of 4.
- **An unknown status is refused with an invalid-status message**, leaving the task unchanged.
- **A relative date posted back unchanged keeps its day number**, also when the task moves to another event.
- **`ITaskSeeding` checks no permission.** Only the demo story uses it.
- **The bulk load answers in English whatever the language**, because agents read it. Loading the same set twice creates the tasks twice.
- **The team page is open to suspended accounts**, so the tasks card there checks for an active account before it offers a place.

## Reference

- [Tasks feature](features/Tasks-feature.md): what people do, the timeline and the bulk load
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
