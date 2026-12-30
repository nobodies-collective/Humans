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
| RunBook | string(10000)? | Markdown; team roles only |
| RunBookUpdatedAt | Instant? | |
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
| LastDay | LocalDate? | Set by stepping down; goes with the row |

**Indexes:** unique (RoleId, Slot); unique (RoleId, UserId); UserId

## RoleTextVersion

One saved version of a role's run book or description. The newest equals the text on the role; a text from before
versions were kept gets its first version when it is next changed.

**Table:** `role_text_versions`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| RoleId | Guid | FK → role_definitions; deleted with the role |
| Kind | RoleText | RunBook, Description |
| Text | string(10000)? | Null when it was cleared |
| SavedByUserId | Guid? | No foreign key; null for a text from before versions, and once the account is deleted |
| SavedAt | Instant | |

**Indexes:** RoleId; SavedByUserId
