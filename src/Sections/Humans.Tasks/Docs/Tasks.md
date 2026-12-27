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

- **Tasks-33.** Every task belongs to a team, and whoever runs that team decides about it.
- **Tasks-12.** A task is tied to an event.
- **Tasks-28.** A task may have more people than places.
- **Tasks-18.** Being on a task never makes anyone a member of its team.

## Actors & Roles

"Manager" means someone who holds the `Tasks.Manage` permission on the task's team or on a team above it.

| Actor | Capabilities |
|-------|--------------|
| Any member | See every task that is not hidden. Take a free place or ask to join, leave their own place, withdraw their own request |
| Confirmed on a task | Set its status, except to cancelled. See it even when hidden |
| Manager | Everything on their teams' tasks: create, edit, move, hide, cancel, delete, link, assign, and answer requests |
| Tasks Admin, Admin | A manager's rights on every team, and the overview at `/Tasks/Admin` |
| Board | See every task, hidden ones included, and the overview |

Agents use the same rights through the `tasks`, `task_mine` and `task_manage` tools; only managers are offered the last one.

## Concepts

- **Task**: a piece of work with an end, owned by a team, optionally tied to an event.
- **Place** (slot): room for one person on a task.
- **Confirmed**, **requested**: on the task, or waiting for a manager's answer.
- **Fixed date**, **relative date**: a calendar date, or a number of days from the event's gate opening day.
- **Blocked**: a status somebody sets by hand, with a note.
- **Waiting on**: shown when a task this one depends on is not finished.
- **Listed tasks**: what the lists show by default: the active event's tasks and those without an event, unfinished only.

## Triggers

None.

## Architecture

**Owning services:** `TaskService` (every rule, permission check, write and email)
**Owned tables:** `task_items`, `task_assignments`, `task_dependencies`
**Caching:** none; traffic is low and all tasks are loaded per request.

| Public interface | For |
|---|---|
| `ITaskRead` | Debug's community figures: who is on a task |
| `ITaskWrite` | Backdoor's bulk load |
| `TasksPolicies`, `TasksPermissions`, `TasksSystemRoles` | The names of the read policy, the `Tasks.Manage` permission and the Tasks Admin role |

What the code does on purpose, and a change could easily break:

- **Two people can take the last place at the same moment.** Nothing locks; it shows as 5 of 4.
- **A relative date posted back unchanged keeps its day number**, also when the task moves to another event.
- **The bulk load answers in English whatever the language**, because agents read it. Loading the same set twice creates the tasks twice.
- **The team page is open to suspended accounts**, so the tasks card there checks for an active account before it offers a place.

## Reference

- [Tasks feature](features/Tasks-feature.md): what people do, the timeline and the bulk load
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
