<!-- freshness:triggers
  src/Sections/Humans.Google/Domain/**
  src/Sections/Humans.Google/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Google owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Google data model

The rules are in [Google.md](Google.md). Enums are stored as text. User and team ids are plain columns without a foreign key.

## TeamGoogleResource

A Drive item or group linked to a team. Unlinking keeps the row.

**Table:** `google_resources`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TeamId | Guid | The owning team |
| ResourceType | GoogleResourceType | see enum below |
| GoogleId | string(256) | Google's id; case-sensitive for Drive |
| Name | string(512) | For Drive, the full folder path; refreshed daily |
| Url | string(2048)? | |
| DrivePermissionLevel | DrivePermissionLevel | What the team's members get; None for groups |
| RestrictInheritedAccess | bool | Closed to access inherited from the parent folder |
| IsActive | bool | False once unlinked |
| ProvisionedAt | Instant | |
| LastSyncedAt | Instant? | |
| ErrorMessage | string(2000)? | The last sync error |

**Indexes:** GoogleId; TeamId; IsActive; unique (TeamId, GoogleId) where active

## WorkspaceIdentityRecord

The Google identity chosen for a member. No row means the default order applies.

**Table:** `google_workspace_identities`

| Property | Type | Notes |
|----------|------|-------|
| UserId | Guid | PK |
| Email | string(256)? | The chosen address; null when the choice was cleared |
| DriveEmail | string(256)? | The address without its plus tag, when Drive accepts only that |
| Status | GoogleEmailStatus | Counts only for the address in `Email` |
| UpdatedAt | Instant | |

## SyncServiceSettings

The sync mode of each service. The rows are created with the table, all in mode None.

**Table:** `google_sync_service_settings`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ServiceType | SyncServiceType | GoogleDrive, GoogleGroups, or Discord (reserved, not built) |
| SyncMode | SyncMode | None, AddOnly, AddAndRemove |
| UpdatedAt | Instant | |
| UpdatedByUserId | Guid? | |

**Indexes:** unique ServiceType

## GoogleSyncOutboxEntry

A queued roster change. Teams hands it over as a `GoogleSyncOutboxEvent`.

**Table:** `google_sync_outbox`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| EventType | string(100) | AddUserToTeamResources or RemoveUserFromTeamResources |
| TeamId / UserId | Guid | |
| OccurredAt | Instant | |
| ProcessedAt | Instant? | Null while waiting |
| RetryCount | int | |
| FailedPermanently | bool | An Admin has to requeue it |
| LastError | string(4000)? | |
| DeduplicationKey | string(200) | |

**Indexes:** (ProcessedAt, OccurredAt); (TeamId, UserId, ProcessedAt); unique DeduplicationKey

## GoogleSyncLogEntry

One grant or removal of access that sync tried.

**Table:** `google_sync_log_entries`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Action | enum | AccessGranted, AccessRevoked or ResourceRejected |
| ResourceId | Guid | Empty when the folder or group has no `google_resources` row |
| UserId | Guid? | Null when the address belongs to nobody in Humans |
| UserEmail | string(500) | The address at that moment |
| Role | string(100) | |
| Source | GoogleSyncSource | What started the sync |
| Success | bool | |
| ErrorMessage | string(4000)? | |
| Description | string(4000) | Names the folder path or group |
| JobName | string(200) | |
| OccurredAt | Instant | |

**Indexes:** ResourceId; UserId; OccurredAt

## DriveSyncRejection

A Drive item that scheduled sync skips because Google answered 404.

**Table:** `google_drive_sync_rejections`

| Property | Type | Notes |
|----------|------|-------|
| FolderId | string(256) | PK; the Google id, so an item without a `google_resources` row can be paused too |
| RejectedAt | Instant | |

## Enums

| Enum | Values |
|------|--------|
| GoogleResourceType | DriveFolder, SharedDrive (reserved), Group, DriveFile |
| DrivePermissionLevel | None, Viewer, Commenter, Contributor, ContentManager, Manager |
| GoogleEmailStatus | Unknown, Valid (Drive accepted it), Rejected (Drive refused it) |
