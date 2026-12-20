<!-- freshness:triggers
  src/Humans.Web/Views/Admin/**
  src/Humans.Web/Views/Shared/_AdminLayout.cshtml
  src/Humans.Web/ViewComponents/AdminSidebarViewComponent.cs
  src/Humans.Base/ViewComponents/AdminNavComposition.cs
  src/Sections/Humans.Users/Views/UsersAdmin/AdminList.cshtml
  src/Sections/Humans.Users/Views/UsersAdmin/AdminDetail.cshtml
  src/Sections/Humans.Users/Views/UsersAdminAccountMerges/**
  src/Sections/Humans.Notifications/Views/**
  src/Humans.Web/Controllers/AdminController.cs
  src/Sections/Humans.Users/Controllers/UsersAdminAccountMergesController.cs
  src/Sections/Humans.Users/Controllers/UsersAdminController.cs
  src/Sections/Humans.Consent/Controllers/AdminLegalDocumentsController.cs
  src/Sections/Humans.Notifications/Controllers/NotificationsController.cs
  src/Sections/Humans.Audit/Services/**
  src/Sections/Humans.Notifications/Services/**
  src/Sections/Humans.Users/Services/AccountMergeService.cs
  src/Sections/Humans.Users/Services/DuplicateAccountService.cs
  src/Sections/Humans.Auth/Services/SystemRoleService.cs
  src/Sections/Humans.Users/Services/AccountProvisioningService.cs
  src/Sections/Humans.Google/Services/SyncSettingsService.cs
-->
<!-- freshness:flag-on-change
  Global control panel — humans list, audit log, notifications, sync settings, duplicate/merge resolution, and admin diagnostics. Review when admin views, role-management surface, or sync-mode plumbing changes.
-->

# Admin

## What this section is for

The Admin section is the global control panel: managing humans (suspending, rejecting, assigning roles, purging in non-production), configuring Google sync, reading the audit log, triaging the notification inbox, and running technical operations like configuration review, in-memory logs, database version, and cache and query stats.

Admin is layered. **UsersAdmin** does human management — the list, detail, role assignments, suspend/unsuspend, reject, and workspace-account provisioning. **Board** reads the same list and detail pages but changes nothing there. **Admin** is the superset and additionally owns technical operations, sync settings, and duplicate-account resolution; Board can open the technical pages read-only. Domain admins like Teams Admin, Camps Admin, and Tickets Admin are separate roles covered in their own section guides.

## Key pages at a glance

- `/Admin` opens Operations. The dashboard and alphabetical sidebar reflect your roles. Pick a section in the sidebar to see its pages as tabs.
- `/Users/Admin` — humans list (Board, UsersAdmin, Admin); filter by `UserState` with values like `?filter=bare`, `?filter=active`, `?filter=suspended`, `?filter=rejected`, and `?filter=deleting`.
- `/Users/Admin/{id}` — per-human detail, with suspend, unsuspend, reject, add role, and end role.
- `/Email/Admin/{id}/Outbox` — per-human email outbox.
- `/Audit` — global audit log, filterable and paginated.
- `/Notifications` — your notification inbox.
- `/Settings#google-sync` — per-service sync mode (Admin only), a tab on the Settings page.
- `/Debug/Configuration`, `/Debug/Logs`, `/Debug/HttpErrors`, `/Debug/Database`, `/Debug/DbStats`, `/Debug/CacheStats`, `/Debug/DbVersion` — technical diagnostics.
- `/Users/Admin/AccountMerges` — the unified duplicate-detection + merge-request queue.
- `/Users/Admin/{id}/Purge` — permanent delete, disabled in production.
- `/Cron` — scheduled jobs and their runs; Board can look, only Admin can run one.

## As a Volunteer

Admin pages are not visible to you.

## As a Coordinator

The Coordinator role does not include global admin access; the domain-specific admin roles (Teams Admin, Camps Admin, Tickets Admin, Finance Admin, and so on) are separate and covered in their respective section guides.

## As a Board member / Admin

### Work the dashboard

Open `/Admin` to see how many signed-in people used Humans in the last five minutes, hour and day. Refresh for new counts. They start over when the app restarts.

Each section pairs a current figure with the tools to investigate it. Use **Coverage** to investigate unfilled shifts or **Find an order** to help a ticket holder. The Humans row shows active profiles and new accounts. Admins can check email sends over the last day and open **Outbox** to investigate a pause or backlog. An unavailable figure means the read failed. Its tools remain accessible.

**Queues** links straight to tabs with work waiting. **More statistics** expands totals and breakdowns such as sign-in methods and preferred languages.

### Manage humans

Open `/Users/Admin`. Search by name or email, filter by `UserState` (`bare`, `active`, `suspended`, `rejected`, `deleting`, `merged`, or `deleted`) or by sync state (`googlerejected` — humans whose Google Workspace email has been permanently rejected by the sync), and click through to a human's detail page. From there you can:

- **Reject** a signup. The action is audited and the human is notified. See [Onboarding](Onboarding.md) for the separate app access and team sync steps.
- **Suspend** or **Unsuspend**. Suspension requires a note; it revokes Google Workspace access on the next sync and ends current memberships. Unsuspension clears the flag and re-queues access.
- **Delete on their behalf** (Admin only), for a person who asked by email. It starts the same request as their own Delete my account: the same grace period, they can still cancel, and the audit entry names you.
- **Add role** or **End role** on the human’s detail page. Each assignment has a start date and an optional end date. Admin and UsersAdmin manage ordinary roles. Only Admin can grant or end Admin. Manage Board seats on `/Governance/Board`. Board alone can read the roster.

Suspend, unsuspend, reject, and role changes are for UsersAdmin and Admin; Board sees the page without those buttons. Every human-admin action writes an audit entry with your user as the actor.

### Read the audit log

`/Audit` shows every audit entry — role changes, suspensions, team join decisions, Google sync events, tier application decisions, anomalous Drive permission changes, workspace-account lifecycle, and more. Filter buttons scope to Anomalous Permissions, Access Granted/Revoked, Suspensions, and Roles. The log is **append-only** — database triggers prevent update and delete — except for entries marked **temporary**, which are deleted once older than the retention period set on `/Settings#retention`; `/Audit/Actions` lists which actions are kept forever and which are temporary. Deleted humans show as "Deleted User" rather than disappearing from the trail. Per-human and per-resource audit views are also linked from the human and resource detail pages.

### Triage the notification inbox

`/Notifications` is your inbox, with three tabs. **Unread** holds what you haven't cleared yet, with **Mark read** on each row and **Mark all as read** at the top (**Mark results read** while a search is active). **My work** lists the work queues that need you, such as consent reviews pending, applications awaiting your vote and failed Google sync events; each shows who it is for ("For the Board", "For Consent Admins") and a count, and opens the page where the work is done. **History** keeps what you have read for the last 30 days. Opening an item with **View →** marks it read. The bell shows a red count for unread items, or a red "!" when some items could not be checked; the popup shows the same Unread tab and a **My work** count. Anyone signed in can clear their own bell. Optional updates can be turned off from the link at the bottom of the page.

Operational exceptions do not go to the bell. They appear in the **Problems** panel on `/Admin`, limited to what you can investigate, each with who owns it and one link to fix it. The panel is hidden when all is well, and says when some checks are unavailable.

### Configure Google sync

The **Google sync** tab of `/Settings#google-sync` (Admin only) sets each Google service to **None**, **AddOnly**, or **AddAndRemove**. **None** is a fast kill switch — no redeploy — that turns off both the scheduled jobs (hourly team sync, daily 03:00 reconciliation) and manual Sync Now for that service.

The sync outbox (`/Google/SyncOutbox`) shows pending and failed events. From there you can **Requeue** a single failed event or **Requeue All Failed** to retry all permanently-failed events in bulk; both actions are audited. On a human's admin detail page (`/Users/Admin/{id}`), **Re-run Google Sync** enqueues sync events for all of that human's teams (Admin only, also audited).

See [Google](Google.md) for the full Google surface.

### Run technical operations

Board can read technical pages. Admin manages system settings. Personal connections and keys have their own permissions.

- **Configuration** (`/Debug/Configuration`) lists every auto-discovered setting, classified as critical, recommended, or optional, with sensitive values masked.
- **Connections** (`/Backdoor`) shows the actions available to you. Permission to sign in to a connected app is separate from permission to create a key. If eligible, manage your own keys here. Copy a new key when it appears, as its value is shown only once. Board can inspect key details. Only Admin can manage someone else’s keys.
- **Logs** (`/Debug/Logs`) shows recent in-memory Serilog entries for quick triage without shelling in.
- **HTTP errors** (`/Debug/HttpErrors`) shows recent HTTP error responses for quick diagnosis.
- **Database** (`/Debug/Database`) shows the database server's version, size, connections and settings, plus per-table row counts, sizes and activity and per-index size and scans.
- **DbStats**, **CacheStats**, **DbVersion** report query statistics, cache hit/miss rates, and applied and pending EF migrations.
- **Cron** (`/Cron`) opens for Board and Admin; only Admin can run a job now.

### Resolve duplicate accounts

People merge their own accounts: adding an address that another account has confirmed mails a link, and confirming it while signed in merges the two. `/Users/Admin/AccountMerges` is for the rest. It lists auto-detected duplicate pairs (humans whose email addresses overlap across `User.Email` and `UserEmail.Email`, with Gmail / Googlemail equivalence) and lets you pick any two accounts by hand. For a pair you pick the survivor and merge; merging tombstones the archived account, re-FKs its data to the survivor, and consolidates all associated data onto the surviving account. **Recently merged** at the bottom shows every merge, self-service or by hand; a merge that stopped part-way is finished by merging the same two accounts again.

### Purge (non-production only)

`/Users/Admin/{id}/Purge` permanently deletes a human and all associated data, severing the OAuth link so the next Google login creates a fresh account. Purge is **disabled in production**, and you cannot purge your own account.

## Related sections

- [Profiles](Profiles.md) — the humans list and per-human detail page are the Profiles admin surface.
- [Teams](Teams.md) — Teams Admin and Coordinator duties live here; system team sync is triggered from the Google overview page (`/Google`).
- [Google](Google.md) — sync settings, workspace accounts, and sync audit views.
- [Governance](Governance.md) — role assignments (Admin, Board, UsersAdmin, Coordinator roles) and tier application vote finalization.
