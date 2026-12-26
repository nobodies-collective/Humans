<!-- freshness:triggers
  src/Sections/Humans.Tasks/**
  tests/Humans.Tasks.Tests/**
-->

# Tasks — Target Shape

The shape this section is converging on, regenerated every section-doctor run and diffed
against the previous run's copy. Not a history: what the section *should* be today.

## 1. What the section does

A team has pieces of work with an end: build the shade structure, book the van, write the
newsletter. The people who run a team write that work down with dates (fixed, or counted from the
event's gate opening), a priority, how many people it wants and what it waits on, and can hide it
from everyone but the team. Members browse every task they may see, pick work from a board of
tasks that still need people, and take a place, or ask to join when the task needs approval; the
team's managers answer those requests and the person gets an email. People on a task move it
along (in progress, blocked with a note, done); managers can also cancel, move or delete it. A
timeline draws the dated work as bars with a graph of what waits on what. The Board and admins
read an overview of every team's counts and blocked work. Agents do the same through three
assistant tools, and a key holder can load a whole set of tasks in one go. Deleting or merging an
account cleans up the places that person held.

## 2. The shapes

| Shape | Members | What the caller is asking |
|---|---|---|
| **Which tasks may I see?** | `ITaskService.GetTasksAsync`, `GetTaskAsync`, `Listed`, `GET /Tasks`, `GET /Tasks/Team/{slug}`, `GET /Tasks/{id}`, `GET /Tasks/Open`, `TeamTasksCardViewComponent`, MCP `tasks` | Every task filtered to the caller, then narrowed to the listed set and the row filters. |
| **What may I do here?** | `ITaskService.GetAccessAsync`, `TasksAccess` | One request's answers for buttons and visibility. |
| **Change a task** | `CreateAsync`, `UpdateAsync`, `SetStatusAsync`, `DeleteAsync`, `AddDependencyAsync`, `RemoveDependencyAsync`, the manager posts, MCP `task_manage` | Validated, permission-checked, audited writes. |
| **Who is on it** | `ClaimAsync`, `ReleaseAsync`, `WithdrawRequestAsync`, `AssignAsync`, `UnassignAsync`, `ApproveRequestAsync`, `DeclineRequestAsync`, MCP `task_mine` | Places and requests, with the two answer emails. |
| **Over time** | `GET /Tasks/Timeline`, `TaskTimeline.Build` | Bars, week list and dependency graph over the same visible set. |
| **What needs an answer** | `ISectionThingsToDo` on `Section`, `GetMetersAsync`, `GET /Tasks/Admin` | Waiting requests per managed team; counts and blocked work for overseers. |
| **Load many** | `ITaskWrite.BulkLoadAsync` (Backdoor) | All-or-nothing planned create with payload-local links. |
| **Tell other sections** | `IUserDataContributor`, `IUserMerge`, `IEmailPreviewContributor`, `IAuditActionContributor`, `ITeamTasksPart` | Fan-outs Tasks answers for GDPR, merges, the email gallery, audit and the team page. |
| **Seed** | `ITaskSeeding` | The demo story's writes as named people, unchecked. |

## 3. Structure

```
Contracts/                 the public face: ITaskRead, ITaskWrite and its bulk DTOs, policy, permission and system-role names
Services/TaskService.cs    every rule: visibility, permission checks, validation, writes, audit, emails, GDPR, merge, bulk load, meters
Services/TasksEmails.cs    the two answer emails; TasksEmailPreviews the gallery samples
Authorization/             TasksAccess (one request's answers) and the policy that gates task_manage discovery
Data/                      TasksDbContext, TaskRepository (singleton, context factory), three tables
Controllers/, Models/, Views/, ViewComponents/   /Tasks pages, the timeline layout and the team-page card
Mcp/                       the tasks, task_mine and task_manage tools over one shared kit
Section.cs                 DI, the TasksAdmin role, the Tasks.Manage permission, nav, policies, badge colours, Home entries
```

- One service holds every rule and every permission check; controllers, the card and the tools
  only translate and pick buttons from `TasksAccess`.
- No caching decorator: the dataset loads whole per call.

## 4. Invariants

- Every write acts as the signed-in caller and refuses anonymous and system callers —
  `TaskService.ManagedAsync`, `TaskCallerTests.OwnPlaceWrite_NobodySignedIn_Denied`.
- Manager writes need `Tasks.Manage` on the task's team, and on the new team to move one —
  `TaskService.RequireManageAsync`, `TaskCallerTests.ManagerWrite_NotManagingTheTeam_Denied`,
  `TasksControllerTests.Edit_AManagerOfBothTeamsMovesTheTask`.
- A person confirmed on a task sets any status but cancelled; nobody else without `Tasks.Manage`
  sets one — `TaskService.SetStatusAsync`, `TaskCallerTests.SetStatus_ConfirmedPerson_MayFinishNotCancel`.
- A hidden task, or any task of a hidden team, is seen only by the team's managers, people on it or
  asking to join, and TasksAdmin, Board and Admin — `TasksAccess.CanSee`,
  `TasksAccessTests.CanSee_HiddenTasksShowOnlyToTheirPeople`.
- A task belongs to an active, non-system team — `TaskService.TeamRefusalAsync`,
  `TaskServiceTests.Create_OnlyActiveNonSystemTeamsCanHaveTasks`.
- Field limits, slots at least one, a due date never before the start, and a relative date only
  with an event — `TaskService.InputRefusals`, `TaskService.OrderRefusal`,
  `TaskServiceTests.Create_RefusesBadInput`, `TaskServiceTests.Create_RefusesADueDateBeforeTheStart`.
- Blocked needs a note and leaving blocked clears it — `TaskService.SetStatusAsync`,
  `TaskServiceTests.SetStatus_Blocked_NeedsANoteUntilUnblocked`.
- No task waits on itself and no circle of waits is stored — `TaskService.Reaches`,
  `TaskBulkLoadTests.Load_DependencyCircle_IsOneProblemNamingItsTasks`,
  `TaskServiceTests.AddDependency_SelfDuplicateOrCircle_Refused`.
- A person is on a task at most once; only confirmed people fill slots; a claim on a full, done or
  cancelled task is refused, while approving and assigning may overfill — `TaskService.ClaimAsync`,
  `TaskClaimingTests.Claim_IsRefusedOnAFullTask`, `TaskClaimingTests.Approve_OverfillsATaskThatFilledUpMeanwhile`.
- Approve and decline touch only a request row, and only they send email —
  `TaskService.RequestOf`, `TaskClaimingTests.OnlyApproveAndDecline_SendEmail`,
  `TaskGdprTests.RequestChanges_TouchOnlyRequestRows`.
- A failed answer email never undoes the answer — `TaskService.SendAnswerAsync`,
  `TaskClaimingTests.Approve_StillSucceeds_WhenTheEmailCannotBeQueued`.
- A bulk load creates everything or nothing, and lists every problem —
  `TaskService.BulkLoadAsync`, `TaskBulkLoadTests.Load_OneBadTaskCreatesNothing`,
  `TaskBulkLoadTests.Load_ListsEveryProblemNotJustTheFirst`.
- Every successful write is audited and a refused one writes nothing —
  `TaskServiceTests.AnyWrite_Succeeds_WritesAnAuditEntry`, `TaskServiceTests.AnyWrite_Refused_WritesNoAuditEntry`.
- Erasure removes a person's places and requests; a merge keeps one row per task, confirmed
  winning — `TaskService.EraseForUserAsync`, `TaskService.ReassignAsync`,
  `TaskGdprTests.Merge_MovesPlaces_ConfirmedWinsOnTask`.

## 5. Seams

- Owner kind: tasks carry an owner kind and id, but only teams own tasks today.

## 6. Deliberately not done

- No caching decorator and no query-side filtering: the whole set loads per call.
- No locking on claims: two claims at once may both land and show as overfilled.
- Waits are shown, never enforced on status.
- No "created by" column: the audit log is the history.
- No identity across bulk loads: loading a payload twice creates the tasks twice.

## Load-bearing weirdness

- `TaskService` implements both the caller-checked `ITaskService` and the unchecked
  `ITaskSeeding`; the actor overloads stay public on the internal class because the tests drive
  the rules through them.
- The bulk load answers in English whatever the request culture (`TaskService.English`): it is an
  agent API, read by one language.
- `TaskService.Erasure` is static because the erasure-coverage architecture test reads it from an
  uninitialized instance.
- `task_manage` sits at the MCP description budget (`McpToolBudgetTests`), so its parameters carry
  few notes.

## History

| Run | Date | Headline | PR |
|---|---|---|---|
| [2026-12-21](../../../../docs/health/runs/2026-12-21-Tasks.md) | 2026-12-21 | First doctor run | nobodies-collective/Humans#1441 |
