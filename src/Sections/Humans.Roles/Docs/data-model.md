<!-- freshness:triggers
  src/Sections/Humans.Roles/Domain/**
  src/Sections/Humans.Roles/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Roles owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Roles data model

The rules are in [Roles.md](Roles.md).

## Role

**Table:** `role_definitions`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| OwnerKind / OwnerId | string(50) / Guid | What the role belongs to, such as `Team` and the team's id; no foreign key |
| Name | string(100) | |
| Slug / CustomSlug | string(100) | Made from the name; both work in links |
| Description | string(2000)? | Markdown |
| SlotCount | int | Number of places |
| Priorities | string(500) | One priority per place: None, Critical, Important, NiceToHave |
| SortOrder | int | |
| Period | RolePeriod | YearRound, Build, Event, Strike |
| EstimatedHours | int? | Hours a year |
| IsPublic | bool | |
| IsCoordinator | bool | |
| PermissionKeys | string(1000) | Empty on a coordinator role |
| GoogleGroupPrefix | string(64)? | The role's email address, without the domain |
| CreatedAt / UpdatedAt | Instant | |

## RoleAssignment

One person in one place. The row is deleted when they leave it.

**Table:** `role_assignments`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| RoleId | Guid | FK → role_definitions; deleted with the role |
| UserId | Guid | A user, not a team member; no foreign key |
| Slot | int | Counted from zero |
| AssignedAt | Instant | |

**Indexes:** unique (RoleId, Slot); unique (RoleId, UserId); UserId

## RoleStepDown

One person stepping down from one role. Deleted when they change their mind, with the role, or with their account.

**Table:** `role_step_downs`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| RoleId | Guid | FK → role_definitions; deleted with the role |
| UserId | Guid | Who steps down; no foreign key |
| StartedAt | Instant | |
| StopsOn | LocalDate | Their last day |
| FreedAt | Instant? | When their place was emptied |
| SuggestedUserId | Guid? | Who they would suggest; that person is not told |
| InProgress / WhereThingsAre / WhoToTalkTo / WishIdKnown | string(2000)? | The note's four answers |
| NoteFinishedAt | Instant? | |
| TalkDeclinedAt | Instant? | They can't have a chat |
| CompletedAt | Instant? | |
| RemindersSent | int | |

The next person is not stored: it is whoever else holds the role.

**Indexes:** RoleId; UserId
