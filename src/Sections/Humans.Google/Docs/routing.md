<!-- freshness:triggers
  src/Sections/Humans.Google/Controllers/**
-->
<!-- freshness:flag-on-change
  The pages and actions of Google: review when a route is added, renamed or removed.
-->

# Google routes

Who may use them: [authorization](authorization.md). Every route is under `/Google`. The sync modes are shown on the Google tab of `/Settings`.

| Page | Shows |
|------|-------|
| `/` | Overview of the integration |
| `/Sync` | What each resource has against what it should have |
| `/SyncResults` | The report of the last system-team sync |
| `/SyncOutbox` | Queued and failed sync events |
| `/ActivityLog` | The newest grants and removals, with filters |
| `/ExternalSharing` | Current [sharing inventory](features/external-sharing.md) by drive, folder and recipient |
| `/Resource/{id}`, `/Human/{id}` | Sync history of one resource or one member |
| `/AllGroups`, `/GroupSettingsResults` | Every group in the domain; groups whose settings changed |
| `/Accounts` | The @nobodies.team accounts |
| `/EmailRenames`, `/EmailFlagViolations` | Addresses renamed at Google; accounts with a wrong primary address |
| `/Teams/{slug}/Resources` | A team's linked resources |

| Action (POST) | Does |
|---------------|------|
| `/SyncSettings` | Changes a sync mode |
| `/ExternalSharing/Scan` | Starts a read-only scan of visible Shared Drives |
| `/SyncSystemTeams` | Syncs the system teams now |
| `/Sync/Preview/{resourceType}` | Computes the differences and changes nothing |
| `/Sync/Execute/{resourceId}`, `/Sync/ExecuteAll/{resourceType}` | Syncs one resource, or all of a type |
| `/SyncOutbox/{id}/Requeue`, `/SyncOutbox/RequeueAll` | Tries failed events again |
| `/Human/{id}/RerunSync` | Queues a sync for all teams of a member |
| `/Human/{id}/ProvisionEmail` | Makes an @nobodies.team account for a member |
| `/CheckGroupSettings`, `/RemediateGroupSettings`, `/RemediateAllGroupSettings` | Checks group settings; repairs one group or all |
| `/LinkGroupToTeam` | Links a group to a team |
| `/CheckEmailRenames` | Looks for addresses renamed at Google |
| `/Accounts/Provision`, `/Accounts/Link` | Makes an account; links one to a member |
| `/Accounts/Suspend`, `/Accounts/Reactivate` | Suspends or restores an account |
| `/Accounts/ResetPassword`, `/Accounts/ResetPasswordAndGenerate2Fa` | Resets a password, the second with a backup code; shown once |
| `/WorkspaceEmail`, `/Admin/{id}/WorkspaceEmail` | Chooses your own Google identity, or another member's |
| `/Teams/{slug}/Resources/LinkDrive`, `…/LinkGroup` | Links a Drive item or a group |
| `/Teams/{slug}/Resources/{resourceId}/PermissionLevel`, `…/RestrictInheritedAccess`, `…/Sync`, `…/Unlink` | Changes, syncs or unlinks one resource |
