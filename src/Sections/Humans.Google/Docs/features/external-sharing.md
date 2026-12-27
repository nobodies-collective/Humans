<!-- freshness:triggers
  src/Sections/Humans.Google/Services/DriveInventoryService.cs
  src/Sections/Humans.Google/Services/Workspace/GoogleDrivePermissionsClient.cs
  src/Sections/Humans.Google/Views/Google/ExternalSharing.cshtml
  src/Sections/Humans.Google/wwwroot/js/drive-explorer.js
-->
<!-- freshness:flag-on-change
  Drive coverage, audience classification, refresh and cache lifetime.
-->

# External sharing

An Admin can find what is shared, with whom and at what level, even on files nobody linked to Humans.
The inventory shows permissions at scan time. It cannot date a grant, identify who made it, or tell who opened a file.

## Coverage

- **Scan drives** runs on request through Cron. It reads drive membership and every page of non-trashed items on each Shared Drive visible to the service account. It never writes to Drive.
- Read permissions where Google reports a direct grant or omits that signal. Keep the direct role when a recipient also inherits access. Show each grant once, with its path. A folder grant can cover many descendants.
- Report incomplete listings, inaccessible folders, unreadable permissions and missing linked items. Invisible drives and items may go undetected. My Drive is outside the inventory.
- Keep the latest completed inventory in RAM until a replacement is ready or Humans restarts. Concurrent requests share a scan. A failed refresh leaves the previous timestamp and results visible alongside the error. A partial result identifies its gaps.
- The Admin page and its JSON responses are marked no-store. Only a running scan needs status requests. The first result opens automatically. During a refresh, **Show new results** switches to the completed scan in place.

## Browsing

Show every visible drive, then only paths to direct shares. Each branch counts high-priority shares and distinct directly shared items in its subtree. The shortcuts count grants across all drives and can overlap. Search stays within the current selection. Selecting an address shows its grants across all drives.

Group at least three sibling files only if their full direct shares match before filtering, including role, audience, link scope and expiry. Never group unidentified grantees. Folders show their own permissions separately from their contents.

## Review priority

Exclude expired, deleted and inherited-only grants and Humans' own service account. The configured Workspace domain determines internal addresses. A verified member email alone does not establish expected access.

- **High** — public or anyone-with-link access, and external writers without a matching team grant.
- **Review** — other external grants, unknown roles or recipients, and internal groups whose membership is unverified.
- **Lower** — internal users and the configured domain with known roles, and external users whose access matches a team grant on that exact item at or below the expected level.

An external roster match still appears under **All external**. Stronger roles and separate grants on children are assessed independently. The inventory does not expand groups or establish effective access under drive restrictions.
