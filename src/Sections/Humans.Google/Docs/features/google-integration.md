<!-- freshness:triggers
  src/Sections/Humans.Google/**
  src/Sections/Humans.Google/Contracts/**
-->
<!-- freshness:flag-on-change
  Google account, resource-management or recipient journeys described below.
-->

# Google resource integration

Teams collaborate through linked Shared Drive resources and Google Groups. [Google.md](../Google.md) owns access rules, roles and what is recorded; [the data model](../data-model.md) lists the tables. Linking, refused addresses, retries and group settings are below. [Workspace provisioning](workspace-account-provisioning.md) covers managed accounts; [group reconciliation](43-google-group-membership-sync.md) and [removal notices](google-removal-notifications.md) describe their separate journeys.

## User Stories

### US-7.1: Connect team collaboration resources

As a team, I want our existing Shared Drive folder connected to Humans so access follows our roster.

### US-7.2: Receive access after joining

As a new team member, I want approved membership reflected in Google access so I can participate in the team's work.

### US-7.3: Remove access after departure

As a team, I want former members' managed access removed so team resources follow current responsibilities. The affected address receives the applicable removal notice.

### US-7.4: Inspect and repair sync drift

As an authorized operator, I preview expected and actual Drive or Group access, inspect errors and role differences, then execute an authorized repair. The stored service mode still controls which changes run; a manual action does not override it.

### US-7.5: Link an existing folder

As a resource manager, I paste a pre-shared Drive folder link into the team's resource page. If the service account cannot reach it, the page explains how to share it before linking.

### US-7.5b: Link an existing file

As a resource manager, I use the same link form for an individual Sheet, Doc, Slides presentation or other Drive file, so the team can manage access without linking its whole parent folder.

### US-7.6: Link an existing group

As a resource manager, I link a Google Group by its email so its membership follows the team's expected roster.

### US-7.7: Unlink a resource

As a resource manager, I remove the team's link when the resource no longer belongs in its active list. Unlinking retains the record and leaves Google permissions for manual cleanup.

### US-7.8: Delegate resource management

As an Admin, I enable department resource management when coordinators should maintain their department's and sub-teams' links. Board readers can inspect those pages without changing resources.

## Rules

### Linking

- The Drive form accepts folder URLs, `open?id=` links, file URLs and Docs, Sheets, Slides or Forms URLs. A bare ID or an `open?id=` link is read as a folder, so a file needs its file URL.
- Linking checks that the service account can reach the item and that its type matches the link. Missing access is fixed by sharing the item with the service account.
- A team cannot link the same Drive item or group twice. Linking one it unlinked earlier restores the old record. When that happens because someone sets the team's group address, they confirm it first.

### What the sync mode does not cover

The mode governs people's access. In mode None, a sync run still creates a claimed group that Google does not have. Restricted folders are closed again only in AddAndRemove. The daily group-settings check does skip mode None, but an Admin can still repair a group's settings by hand. Creating a Drive subfolder for a workgroup fails in Drive mode None.

### Failed and missing items

- Drive reconciliation retries a permission listing, a grant or a role change twice in the same pass (after 1 second, then 3) when Google reports a transient error. Monitor's Drive activity reads do the same.
- When Google answers 404 for an item's permissions, scheduled sync pauses that item. The first failure fails the run; later runs skip the item. A sync started by hand tries it again and lifts the pause if the read succeeds, even in mode None. Relinking under a new Google ID starts unpaused.
- A queued join is retried up to 10 times. A permanent refusal (400, 403 or 404) stops at once, and an Admin can requeue it. If any grant in the event could still succeed, the event is retried.

### Refused addresses

- Drive marks an address Rejected when Google says the address itself cannot be used, such as one without a Google account. Outages, rate limits and missing service-account permission never mark it.
- One Drive internal error proves nothing. The address is marked only when that member's previous grant on the same item, in an earlier pass, failed the same way.
- When Drive refuses a plus address outside Gmail, sync tries the address without its tag. If Drive accepts that, later Drive syncs use it and the sync log names both. Groups keep the full address. If the base address fails too, the first refusal stands.
- An address is marked Valid only after Google accepts a Drive grant for it. That never overrides Rejected.

### Group settings

New groups get one configured set of settings: who may join, view, post and moderate, plus conversation history and the collaborative inbox. The daily job restores any that changed and audits each repair. One group's failure does not stop the others.
