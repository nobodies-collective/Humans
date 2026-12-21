<!-- freshness:triggers
  src/Sections/Humans.Issues/Domain/**
  src/Sections/Humans.Issues/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Issues owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Issues data model

The rules are in [Issues.md](Issues.md).

## Issue

**Table:** `issues`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ReporterUserId | Guid | Users.User (scalar only) |
| Section | string (64)? | Name of a declared queue; null means the Admin queue |
| Category | IssueCategory | Stored as string (32) |
| Title | string (200) | Required |
| Description | string (5000) | Required |
| PageUrl | string (2000)? | The page the help widget was opened on; null for the full form and the API |
| UserAgent | string (1000)? | The reporter's browser |
| AdditionalContext | string (2000)? | The reporter's roles when they filed, and other context |
| ScreenshotFileName | string (256)? | Original file name |
| ScreenshotStoragePath | string (512)? | File storage key `uploads/issues/{issueId}/{guid}.{ext}` |
| ScreenshotContentType | string (64)? | `image/jpeg`, `image/png` or `image/webp` |
| Status | IssueStatus | Stored as string (32); default Triage |
| GitHubIssueNumber | int? | Positive |
| DueDate | LocalDate? | Set only when the issue is filed |
| AssigneeUserId | Guid? | Users.User (scalar only) |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |
| ResolvedAt | Instant? | When it was closed; cleared on reopening. Starts the retention period |
| ResolvedByUserId | Guid? | Users.User (scalar only) |

**Indexes:** `Status`, `CreatedAt`, `ReporterUserId`, `AssigneeUserId`, `Section`, `(Section, Status)`.

**Aggregate-local navs:** `Issue.Comments`.

## IssueComment

**Table:** `issue_comments`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| IssueId | Guid | FK → Issue (`OnDelete: Cascade`) |
| SenderUserId | Guid? | Users.User (scalar only); null after the author was erased |
| Content | string (5000) | Markdown |
| CreatedAt | Instant | |

**Indexes:** `IssueId`, `CreatedAt`.

Whether a comment is from the reporter follows from comparing `SenderUserId` with the issue's `ReporterUserId`.

## IssueStatus

| Value | Description |
|-------|-------------|
| Triage | New, not picked up yet |
| Open | Acknowledged |
| InProgress | Being worked on |
| Resolved | Closed: fixed or answered |
| WontFix | Closed: will not be done |
| Duplicate | Closed: same as another issue |

## IssueCategory

| Value | Description |
|-------|-------------|
| Bug | Something is broken |
| Feature | Something is missing |
| Question | A question |
