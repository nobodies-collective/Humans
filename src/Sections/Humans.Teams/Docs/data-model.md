<!-- freshness:triggers
  src/Sections/Humans.Teams/Domain/**
  src/Sections/Humans.Teams/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Teams owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Teams data model

The rules are in [Teams.md](Teams.md). Enums are stored as text. User ids are plain columns without a foreign key.

## Team

**Table:** `teams`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK; system teams have the fixed ids below |
| Name | string(256) | |
| Description | string(2000)? | |
| Slug / CustomSlug | string(256) | The addresses of the team page; both work |
| ParentTeamId | Guid? | FK → teams; null for a department |
| SystemTeamType | SystemTeamType | None for an ordinary team |
| IsActive | bool | |
| RequiresApproval | bool | Joining needs an approved request |
| IsHidden / IsSensitive | bool | |
| IsPromotedToDirectory | bool | A sub-team also listed in the directory |
| HasBudget | bool | The team has a budget |
| EarlyEntryEnabled | bool | |
| GoogleGroupPrefix | string(64)? | The team's group address, without the domain |
| IsPublicPage | bool | Always false on a sub-team |
| ShowCoordinatorsOnPublicPage | bool | |
| PageContent | string(50000)? | Markdown |
| CallsToAction | jsonb | At most three: text, link, style; at most one primary |
| PageContentUpdatedAt / PageContentUpdatedByUserId | Instant? / Guid? | |
| CreatedAt / UpdatedAt | Instant | |

**Indexes:** unique Slug; unique CustomSlug and unique GoogleGroupPrefix where set; IsActive; SystemTeamType

## TeamMember

One membership. Ended ones are kept.

**Table:** `team_members`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TeamId | Guid | FK → teams |
| UserId | Guid | |
| Role | TeamMemberRole | Member or Coordinator; a copy of the role held in Roles |
| JoinedAt | Instant | |
| LeftAt | Instant? | Null while a member |

**Indexes:** unique (TeamId, UserId) where LeftAt is null; (TeamId, UserId); UserId; Role

## TeamJoinRequest

**Table:** `team_join_requests`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TeamId | Guid | FK → teams |
| UserId | Guid | |
| Status | TeamJoinRequestStatus | Pending, Approved, Rejected, Withdrawn |
| Message | string(2000)? | From the person asking |
| RequestedAt / ResolvedAt | Instant / Instant? | |
| ReviewedByUserId | Guid? | |
| ReviewNotes | string(2000)? | The reason, when rejected |

**Indexes:** TeamId; UserId; Status; (TeamId, UserId, Status)

## TeamJoinRequestStateHistory

Every status a request had. Rows are only added.

**Table:** `team_join_request_state_history`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TeamJoinRequestId | Guid | FK → team_join_requests |
| Status | TeamJoinRequestStatus | |
| ChangedAt / ChangedByUserId | Instant / Guid | |
| Notes | string(2000)? | |

**Indexes:** TeamJoinRequestId; ChangedAt

## TeamEarlyEntryGrant

**Table:** `team_early_entry_grants`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TeamId | Guid | FK → teams |
| UserId | Guid | |
| EventSettingsId | Guid? | The event in Settings; null only on old grants |
| EntryDate | LocalDate | |
| ProjectName | string(256) | |
| CreatedAt / CreatedByUserId / UpdatedAt | — | |

**Indexes:** TeamId; UserId

## VolunteerNote

A coordinator's note about a volunteer. Rows are only added.

**Table:** `team_volunteer_notes`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TeamId | Guid | FK → teams |
| UserId | Guid | The volunteer |
| EventSettingsId | Guid | The event in Settings |
| Text | string(2000) | |
| CreatedAt / CreatedByUserId | Instant / Guid | |

**Indexes:** TeamId; UserId

## TeamRoleDefinition and TeamRoleAssignment

**Tables:** `team_role_definitions`, `team_role_assignments`

The old named roles, replaced by [Roles](../../Humans.Roles/Docs/data-model.md) and waiting to be dropped. No page reads or writes them.

## SystemTeamType

| Value | Team id |
|-------|---------|
| Volunteers | `00000000-0000-0000-0001-000000000001` |
| Coordinators | `00000000-0000-0000-0001-000000000002` |
| Board (inactive) | `00000000-0000-0000-0001-000000000003` |
| Asociados (inactive) | `00000000-0000-0000-0001-000000000004` |
| Colaboradors (inactive) | `00000000-0000-0000-0001-000000000005` |
| BarrioLeads | `00000000-0000-0000-0001-000000000006` |
