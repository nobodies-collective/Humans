<!-- freshness:triggers
  src/Sections/Humans.Google/**
  src/Sections/Humans.Google/Contracts/**
  src/Sections/Humans.Teams.Contracts/ISystemTeamSync.cs
  src/Sections/Humans.Monitor/Services/DriveActivityMonitorService.cs
  src/Sections/Humans.Users/Views/UsersAdmin/AdminDetail.cshtml
  src/Sections/Humans.Users/Services/UserEmailService.cs
-->
<!-- freshness:flag-on-change
  Sync mode invariants, Shared-Drive-only constraint, GoogleEmailStatus rules, and reconciliation gateway operations — review when Google services/entities/controller change.
-->

# Google

## Purpose

Google keeps the association's Google Workspace in step with who is in which team. When someone joins a team they get its shared folders and its group mail; when they leave, both go. The section also runs the @nobodies.team accounts.

**What good looks like.** Nobody has to share a folder or edit a mailing list by hand. A new team member can work within a day, and someone who left can't read the team's files any more. When Google and Humans disagree, an Admin can see the difference before repairing it, and can look up who was given or lost what, and why.

**Deliberate choices.** The rosters in Humans decide, and Google follows. Files live on Shared Drives, so they belong to the association and not to whoever made them. Humans never acts in Google as one of its members. An Admin can switch each kind of sync to add people only, or off.

**Out of scope.** Who belongs to a team is decided in Teams, Workgroups, Camps, Shifts, Governance and Roles. Watching Drive for changes made outside Humans is Monitor's. Signing in with Google is Auth's.

## Invariants

- **Google-3.** Only this section changes access in Google; the other sections say who should have it.
- **Google-1.** Humans acts in Google as its own service account and never as a person.
- **Google-2.** Managed Drive resources live on Shared Drives, never in someone's My Drive.
- **Google-4.** The rosters in Humans decide: sync gives the access they claim and takes away the rest, as far as the sync mode allows.
- **Google-20.** The credentials of a new @nobodies.team account go to the member's personal address.
- **Google-23.** Erasing a person suspends every @nobodies.team mailbox on their account.
- **Google-14.** A member's Google account is always one of their own verified addresses.

## Actors & Roles

| Actor | May |
|-------|-----|
| Member | Choose which of their own verified addresses is their Google identity |
| Holder of `Google.Manage` on a department (its coordinators hold it) | Link, unlink and sync the resources of that department and its sub-teams, while `TeamResourceManagement:AllowCoordinatorsToManageResources` is on |
| Someone who manages a team | Provision an @nobodies.team account for a member of that team |
| Teams Admin | Manage the resources of every team; see and preview the sync status |
| Board | See and preview the sync status, see every team's resources and the sync history; change nothing |
| Users Admin | Choose a member's Google identity, provision a member's @nobodies.team account, see a member's sync history |
| Admin | Everything above, plus sync modes, running a sync, [external sharing](features/external-sharing.md), group settings, failed sync events, the activity log, and suspending, linking or resetting @nobodies.team accounts |

## Concepts

- **Resource**: a folder or file on a Shared Drive, or a Google Group, linked to a team.
- **Google identity**: the one address of a member that Google access is given to.
- **Sync mode**: None, AddOnly or AddAndRemove, set separately for Drive and for Groups.
- **Claim**: a section saying "these people should have this folder or group". Google joins the claims together.
- **Drift**: the difference between what is claimed and what Google has.
- **Reconciliation**: comparing the two and repairing the drift.

## Triggers

- **Unlinking a resource** takes access from nobody.

## Architecture

**Owning services:** `GoogleDriveAccessSyncService` (Drive), `GoogleGroupSyncService` (groups), `GoogleWorkspaceSyncService` (provisioning, queued joins, group settings, restricted folders), `TeamResourceService` (linked resources), `WorkspaceIdentityService` (Google identities), `EmailProvisioningService` and `GoogleAdminService` (@nobodies.team accounts), `SyncSettingsService` (modes), `GoogleSyncOutboxService` (queue), `GoogleSyncLogService` (log), `GoogleTranslationClient` (translation)
**Owned tables:** `google_resources`, `google_workspace_identities`, `google_sync_service_settings`, `google_sync_outbox`, `google_sync_log_entries`, `google_drive_sync_rejections`
**Caching:** only the sync modes (`CachingSyncSettingsService`).

| Public interface | For |
|---|---|
| `IGoogleGroupMembershipSource` | A section that claims group members implements it (Teams, Camps, Governance, Roles, Shifts, Workgroups) |
| `IGoogleDriveAccessSource` | A section that claims Drive access implements it (Teams, Workgroups, Governance) |
| `IGoogleGroupSync` | Asking for one group to be synced |
| `IGoogleSyncWrite`, `IGoogleSyncOutboxService` | Making a team's group or a folder, and asking for a sync |
| `IGoogleSyncService` | Checking that a folder can be reached |
| `ITeamResourceService` | Reading a team's resources and looking up a pasted Drive link |
| `IGoogleService` | Reading members' Google identities (Users) |
| `IEmailProvisioningService` | Provisioning an account from a team page (Teams) |
| `IGoogleTranslationService` | Translating texts (Surveys, Governance) |
| `IGoogleDriveActivityClient` | Reading Drive activity (Monitor, Teams) |

What the code does on purpose, and a change could easily break:

- **An inherited permission can't be deleted on the child folder.** Google lists it there but answers 403. That is final for the pass, not an error to retry.
- **When a section cannot say who should have access, sync takes nobody's access away.** An empty answer would otherwise empty the folder.
- **A role change is an update, never delete and recreate.** If the second call failed, the person would be left without access.
- **Some passing Drive faults look permanent.** Rate limits can come as 403, and "an internal error has occurred" as 400. Both are retried.
- **Drive file IDs are case-sensitive.**
- **`files.get` on a Shared Drive's root returns the name "Drive".** Only `drives.get` gives the real name.
- **Google reports Gmail addresses without dots and plus tags.** Compare with `GmailAliasEmailComparer`; other domains keep their exact local part.
- **A group can be found by an alias.** Store the address and ID Google returns, or one group could be linked twice.
- **A list that fails halfway fails whole.** A partial list would look like missing members.
- **Drive Activity names some people by an ID nobody can look up.** That is routine.
- **Provisioning reads the personal address before it adds the @nobodies.team one**, because adding it changes where the member's mail goes.
- **Erasure reads the raw account.** A normal lookup follows a merged account to its survivor and would suspend the wrong mailbox.
- **A change already sent to Google is always logged**, even if the app is stopping or the admin closed the tab.
- **An unknown address in the sync log is matched to its best owner**: verified first, then most recently updated. A wrong match would put the row in another person's export.
- **A change to a team's roster and its queued event are saved together**, or a join could be lost.
- **The names `GoogleIntegrationDbContext`, `Humans.GoogleIntegration.Data.Migrations` and the audit subject `GoogleResource` stay.** The migration history and stored audit rows depend on them.
- **A translation request returns a text for every input or fails as a whole.**

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
