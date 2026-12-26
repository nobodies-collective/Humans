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

**Access**

- **Google-1.** Humans acts in Google as its own service account and never as a person.
- **Google-31.** The service account of Humans has no domain-wide delegation, the Google right that would let it act as any member.
- **Google-2.** Managed Drive resources live on Shared Drives, never in someone's My Drive.
- **Google-3.** Only the Google section changes access in Google.
- **Google-4.** Sync takes away any access to a managed Drive item or group that no roster claims, when the sync mode allows removal.
- **Google-5.** In the mode "None", a sync changes nobody's access.
- **Google-28.** In the mode "AddOnly", a sync only gives access.
- **Google-29.** In the mode "AddAndRemove", a sync gives and takes away access.
- **Google-30.** Scheduled and manual syncs follow the sync mode in the same way.
- **Google-6.** Previewing a sync never changes anything in Google.
- **Google-7.** Someone whose signup was rejected, who is suspended or whose account is pending deletion has no right to Google access, even while still on a roster.
- **Google-32.** A queued join never gives Google access to someone who was rejected or suspended, or whose account is pending deletion.
- **Google-8.** Each person gets the highest access level that any team or section asks for them on a Drive item.
- **Google-9.** If more than one section claims a Google Group, sync reports an error and leaves the members of the group unchanged.
- **Google-10.** If a section cannot say who should have Drive access, sync takes away or lowers nobody's Drive access, though it may still add people.
- **Google-11.** If someone raised a person's Drive role by hand, sync in AddAndRemove mode lowers it to the level that the sections claim for that person.
- **Google-12.** Access inherited from a parent folder is never removed or lowered at the child folder, unless that folder is restricted (Google-13).
- **Google-13.** A restricted folder does not inherit access from its parent folder.
- **Google-33.** The daily job flags a restricted folder that inherits access again, and repairs it when the sync mode allows removals.

**Google identity**

- **Google-14.** Google access goes to a member's verified address, in this order: their chosen or only @nobodies.team address, another address they chose, their primary address, the first in the alphabet.
- **Google-15.** Only the member, a Users Admin or an Admin can choose the member's Google identity.
- **Google-34.** Provisioning an @nobodies.team account for a member makes that address their Google identity.
- **Google-35.** Sync never switches a member's Google identity to another address.
- **Google-16.** When accounts merge, the surviving account keeps its own Google identity.
- **Google-17.** After Drive refuses an address, sync stops trying to give it access until someone selects the address again or the member's Google identity changes.
- **Google-18.** When Google Drive refuses an address, the access that the address already has is not removed.
- **Google-36.** When Google Drive refuses an address, its Google Groups are not affected.

**@nobodies.team accounts**

- **Google-19.** A Users Admin or Admin can provision an @nobodies.team account for any member.
- **Google-37.** Someone who manages a team can provision an @nobodies.team account only for members of that team.
- **Google-20.** A new member account's credentials go to the member's personal address, never to an @nobodies.team mailbox.
- **Google-21.** Once Google has created an account, reset a password or issued a backup code, a failed audit entry never withholds the credentials.
- **Google-22.** The combined password reset and backup code is refused for an account that Google reports as already enrolled in 2FA.

**Personal data and records**

- **Google-23.** Erasing a person first suspends every verified @nobodies.team mailbox on their account, and stops if one cannot be suspended, so the erasure can be retried.
- **Google-24.** Erasing an account that was merged away never touches the surviving account's mailboxes or sync history.
- **Google-25.** A personal data export includes the member's Google identity, the sync-log entries about them and their queued sync events.
- **Google-38.** Erasing a person deletes their Google identity, the sync-log entries about them and their queued sync events.
- **Google-26.** Without Google credentials, sync changes nothing in Google and records nothing as synced.
- **Google-39.** Queued sync events wait while the Google credentials are missing.
- **Google-40.** In Production, all work that needs Google, apart from sync, fails when the credentials are missing, and names the missing setting.
- **Google-41.** When the Google credentials are missing, only a host outside Production acts as if the Google work was done.

## Actors & Roles

| Actor | May |
|-------|-----|
| Member | Choose which of their own verified addresses is their Google identity |
| Holder of `Google.Manage` on a department (its coordinators hold it) | Link, unlink and sync the resources of that department and its sub-teams, while `TeamResourceManagement:AllowCoordinatorsToManageResources` is on |
| Someone who manages a team | Provision an @nobodies.team account for a member of that team |
| Teams Admin | Manage the resources of every team; see and preview the sync status |
| Board | See and preview the sync status, see every team's resources and the sync history; change nothing |
| Users Admin | Choose a member's Google identity, provision a member's @nobodies.team account, see a member's sync history |
| Admin | Everything above, plus: sync modes, running a sync, group settings, failed sync events, the activity log, and suspending, linking or resetting @nobodies.team accounts |

## Negative Access Rules

- Teams Admins, coordinators and the Board **cannot** change a sync mode, run a sync over all resources or repair group settings.
- A member **cannot** choose another member's Google identity, or an address that is not their own and verified.
- Someone who holds `Google.Manage` only on a sub-team **cannot** manage any resources, because the permission counts only on a department.
- The Board **cannot** link, unlink or sync a team's resources.
- A Users Admin **cannot** open the list of @nobodies.team accounts, or suspend or reset one.

## Concepts

- **Resource**: a folder or file on a Shared Drive, or a Google Group, linked to a team.
- **Google identity**: the one address of a member that Google access is given to.
- **Sync mode**: None, AddOnly or AddAndRemove, set separately for Drive and for Groups.
- **Claim**: a section saying "these people should have this folder or group". Google joins the claims together.
- **Drift**: the difference between what is claimed and what Google has.
- **Reconciliation**: comparing the two and repairing the drift.

## Triggers

- **Joining a team** queues an event that, within about ten minutes, gives the person Drive access and asks for their group membership.
- **Leaving a team or being removed from it** ends the person's group membership at the next hourly sync.
- **Leaving a team or being removed from it** ends the person's Drive access at the next daily reconciliation.
- **Every day at 02:30 UTC** all Drive items, groups, folder names, restricted folders and group settings are checked.
- **A failed part of the daily Google check** shows red on `/Cron`.
- After the hourly system-team sync, all group memberships are reconciled.
- When someone loses access, they get a [removal notice](features/google-removal-notifications.md).
- **Linking a resource to a team** gives the current members access at the next sync.
- **Unlinking a resource** takes access from nobody, so people keep it until someone removes them in Google.
- **Deactivating a team** also deactivates its Drive items at the next full Drive sync, if the mode is AddAndRemove and the items synced without an error.
- When a team claims a group that Google does not have, the group is made, unless nobody is in it.
- When a member's chosen address leaves their account, the choice is cleared and the default order applies.
- **Choosing a new Google address, or choosing a refused address again,** moves the member's access to that address at the next sync.
- **Every grant and removal of Google access**, applied or failed, is in the sync log.
- **Every change to a link, sync mode or Google identity, every action on an @nobodies.team account and every repair** is in the audit log.
- **An action on an @nobodies.team account** is audited under the member the account belongs to.
- The sync log is deleted after the app-wide retention period.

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
