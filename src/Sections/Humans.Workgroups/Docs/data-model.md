<!-- freshness:triggers
  src/Sections/Humans.Workgroups/Domain/**
  src/Sections/Humans.Workgroups/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Workgroups owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Workgroups data model

The rules are in [Workgroups.md](Workgroups.md). References to people, surveys and Holded accounts are bare ids, with no foreign key. Ids of people who acted are set to null when that person is erased.

## Workgroup

**Table:** `workgroups`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Name | string(200) | |
| Slug | string(100) | The group's part of the web address. Indexed, not unique: the service keeps it unique |
| Purpose | string(4000) | Markdown |
| Deliverable | string(500) | One line |
| DeliverableKind | WorkgroupDeliverableKind | |
| Audience | WorkgroupAudience | |
| TargetDate | LocalDate? | |
| Status | WorkgroupStatus | Indexed |
| DormantReason | WorkgroupDormantReason? | Null unless Dormant |
| DriveFolderId | string(100)? | Null until registered. Unique where set |
| DiscordChannelUrl | string(500)? | http or https only |
| GoogleGroupPrefix | string(64)? | The email address before the @, on the organisation's Google domain |
| IsSensitive | bool? | Null reads as false |
| Reasons | string(4000)? | Why it was refused, withdrawn or closed; cleared on reactivation |
| AppliedByUserId | Guid? | |
| AppliedAt, RegisteredAt, EndedAt | Instant, Instant?, Instant? | |
| CreatedAt, UpdatedAt | Instant | |
| BudgetAmount | decimal(18,2)? | Euros. Null means no budget |
| HoldedAccountNumber | int? | Kept when the budget is removed |
| HoldedAccountId | string(64)? | |

## WorkgroupMember

**Table:** `workgroup_members`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| WorkgroupId | Guid | FK → Workgroup, cascade |
| UserId | Guid | Indexed |
| Role | WorkgroupMemberRole | |
| JoinedAt | Instant | When they asked, until approval; then when they were approved |
| LeftAt | Instant? | Set on leaving, and on a request that was declined or withdrawn |
| IsPending | bool? | A request to join. Null reads as false |

Unique on (`WorkgroupId`, `UserId`) where `LeftAt` is null.

## WorkgroupMeeting

**Table:** `workgroup_meetings`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| WorkgroupId | Guid | FK → Workgroup, cascade. Indexed with `StartUtc` |
| Title | string(200) | |
| StartUtc, EndUtc | Instant | The first date of a repeating meeting |
| RecurrenceRule | string(500)? | RFC 5545 rule; null for a single meeting. Later dates are not stored |
| RecurrenceTimezone | string(100)? | The zone it repeats in, so 19:00 stays 19:00 all year. Set exactly when the rule is |
| Description | string(4000)? | |
| Location, LocationUrl | string(500)?, string(2000)? | The link is http or https only |
| IsPublic | bool | On everyone's calendar, not only the members'. Set by the group's coordinators or the Board |
| Minutes | text? | Old notes, shown but not editable |
| CreatedByUserId | Guid? | |
| CreatedAt, UpdatedAt | Instant | |
| DeletedAt | Instant? | Soft delete |

## WorkgroupLogEntry

**Table:** `workgroup_log_entries`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| WorkgroupId | Guid | FK → Workgroup, cascade. Indexed with `OccurredOn` |
| Kind | WorkgroupLogKind | Stored by name |
| OccurredOn | LocalDate | |
| Title | string(200)? | |
| Body | string(16000)? | Markdown |
| AuthorUserId | Guid? | |
| DocumentId | Guid? | FK → WorkgroupDocument, set null |
| SurveyId | Guid? | On old entries only |
| MeetingId | Guid? | FK → WorkgroupMeeting, set null. Meeting notes only; `OccurredOn` says which date of the series |
| CreatedAt, UpdatedAt | Instant | |

## WorkgroupDocument

**Table:** `workgroup_documents`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| WorkgroupId | Guid | FK → Workgroup, cascade. Indexed with `Status` |
| Title | string(200) | |
| Kind | WorkgroupDocumentKind | |
| Body | text | Markdown |
| Status | WorkgroupDocumentStatus | |
| CommentCategories | jsonb list of strings | At most 100 characters each |
| CommentsOpenAt, CommentsCloseAt | Instant? | The comment period |
| DeliveredAt | Instant? | |
| Disposition | WorkgroupDisposition? | The Board's answer |
| DispositionNote | string(4000)? | |
| DispositionAt, DispositionByUserId | Instant?, Guid? | |
| CreatedByUserId, UpdatedByUserId | Guid? | |
| CreatedAt, UpdatedAt | Instant | |

## WorkgroupDocumentComment

**Table:** `workgroup_document_comments`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| DocumentId | Guid | FK → WorkgroupDocument, cascade. Indexed with `Category` |
| Category | string(100) | As the document had it when the comment was written |
| AuthorUserId | Guid? | |
| Body | string(4000) | Markdown |
| CreatedAt | Instant | |
| Disposition | WorkgroupCommentDisposition | |
| Response | string(4000)? | The group's answer |
| RespondedByUserId, RespondedAt | Guid?, Instant? | |
| HiddenAt, HiddenByUserId | Instant?, Guid? | |
| HiddenReason | string(500)? | |

## WorkgroupsSettings

**Table:** `workgroup_settings`

| Property | Type | Notes |
|----------|------|-------|
| Id | int | Always 1 |
| RootDriveFolderId | string(1000) | The Drive folder that holds every group's folder. Until it is first saved here, the older key in Settings is read |

## Enums

- `WorkgroupStatus`: Applied, Referred, Active, Refused, Withdrawn, Dormant
- `WorkgroupDormantReason`: Delivered, Abandoned, Quiet
- `WorkgroupDeliverableKind`: Recommendation, DraftPolicy, DecisionBrief, Report, AssemblyProposal, ResolutionProposal, DepartmentRegistration, Consultation, Event, Other
- `WorkgroupAudience`: Board, Assembly, Community
- `WorkgroupMemberRole`: Member, Coordinator
- `WorkgroupDocumentKind`: Deliverable, AnnualReport, Other
- `WorkgroupDocumentStatus`: Draft, Published, Delivered
- `WorkgroupDisposition`: Accepted, Declined, Deferred, Noted
- `WorkgroupCommentDisposition`: Pending, Accepted, Rejected, Incorporated, Noted
- `WorkgroupLogKind`, written by people: Update, Disclosure, StatusRequested, Note, MeetingNotes. Every other kind is written by the system
