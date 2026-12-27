<!-- freshness:triggers
  src/Sections/Humans.Google/Services/DriveInventoryService.cs
  src/Sections/Humans.Google/Services/Workspace/GoogleDrivePermissionsClient.cs
  src/Sections/Humans.Google/Views/Google/ExternalSharing.cshtml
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
- The process holds one result in RAM until another scan starts or the app restarts. Concurrent requests share a scan. Filtering and expanding folders use the loaded tree. The browser response is marked no-store.

## Recipients

Exclude expired or deleted grants, internal users, the configured domain and Humans' own service account.
Show public and link access, other domains, external users, unidentified recipients and groups. Groups can include outsiders even when their address is internal. The inventory does not expand membership or prove effective access under drive restrictions.

**Expected** means the recipient matches a roster identity on the same item and the role is within the claimed level. A stronger role or separate child grant needs its own review. **Known member** means a verified email matched without that confirmation. Both remain visible.
