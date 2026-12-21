<!-- freshness:triggers
  src/Sections/Humans.Tasks/Domain/**
  src/Sections/Humans.Tasks/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Tasks owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Tasks data model

The rules are in [Tasks.md](Tasks.md).

## TaskItem

One task. The class is `TaskItem` because .NET already has a `Task`. Who created it is in the audit log only.

**Table:** `task_items`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| OwnerKind | string (50) | Always `Team` |
| OwnerId | Guid | Teams.Team (scalar only) |
| Title | string (200) | Required |
| Description | string (4000)? | Markdown |
| EventId | Guid? | Settings event record (scalar only) |
| StartDate | LocalDate? | Fixed start; at most one of this and `StartDayOffset` |
| StartDayOffset | int? | Days from gate opening day (day 0), negative before it |
| DueDate | LocalDate? | Fixed due date; at most one of this and `DueDayOffset` |
| DueDayOffset | int? | As `StartDayOffset` |
| Status | TaskItemStatus | Stored as string (50) |
| BlockedNote | string (500)? | Set only while Blocked |
| Priority | SlotPriority | Teams' enum, stored as string (50); default Important |
| SlotCount | int | Places; default 1 |
| NeedsApproval | bool | |
| ApprovalReason | string (200)? | Kept only while `NeedsApproval` is on |
| IsHidden | bool | |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

**Indexes:** `(OwnerKind, OwnerId)`, `EventId`.

## TaskAssignment

One person on a task, or asking to join. Leaving deletes the row.

**Table:** `task_assignments`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TaskItemId | Guid | FK → TaskItem (`OnDelete: Cascade`) |
| UserId | Guid | Users.User (scalar only) |
| State | TaskAssignmentState | Stored as string (50) |
| CreatedAt | Instant | |

**Indexes:** unique `(TaskItemId, UserId)`; `UserId`.

## TaskDependency

One task waiting on another.

**Table:** `task_dependencies`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TaskItemId | Guid | The waiting task; FK → TaskItem (`OnDelete: Cascade`) |
| DependsOnTaskItemId | Guid | The task it waits on; FK → TaskItem (`OnDelete: Cascade`) |

**Indexes:** unique `(TaskItemId, DependsOnTaskItemId)`; `DependsOnTaskItemId`.

## TaskItemStatus

| Value | Int | Description |
|-------|-----|-------------|
| Todo | 0 | Default |
| InProgress | 1 | |
| Blocked | 2 | Needs a note |
| Done | 3 | Finished |
| Cancelled | 4 | Finished; only a manager sets it |

## TaskAssignmentState

| Value | Int | Description |
|-------|-----|-------------|
| Requested | 0 | Waiting for a manager's answer; takes no place |
| Confirmed | 1 | On the task |
