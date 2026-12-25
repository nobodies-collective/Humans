<!-- freshness:triggers
  src/Sections/Humans.Consent/Domain/**
  src/Sections/Humans.Consent/Data/*Configuration.cs
-->
<!-- freshness:flag-on-change
  The tables Consent owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Consent data model

The rules are in [Consent.md](Consent.md).

## LegalDocument

**Table:** `consent_legal_documents`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Name | string (256) | |
| TeamId | Guid | Teams.Team (scalar only). The Volunteers team means everyone |
| GracePeriodDays | int | Default 7 |
| GitHubFolderPath | string (512)? | Folder in the legal repository |
| CurrentCommitSha | string (40) | Blob SHA of the last synced Spanish file |
| IsRequired | bool | |
| IsActive | bool | False once archived |
| CreatedAt | Instant | |
| LastSyncedAt | Instant | Moves even when nothing changed |

**Indexes:** `IsActive`; `(TeamId, IsActive)`.

## DocumentVersion

**Table:** `consent_document_versions`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| LegalDocumentId | Guid | FK to `consent_legal_documents`, cascade |
| VersionNumber | string (50) | `v1.0`, `v2.0` and so on |
| CommitSha | string (40) | The Spanish file's blob SHA, despite the name |
| Content | jsonb | Text by language code; `es` is binding |
| EffectiveFrom | Instant | When the sync published it |
| RequiresReConsent | bool | False only for a first version |
| PendingReConsentBatchId | Guid? | Set until the emails for this version went out |
| CreatedAt | Instant | |
| ChangesSummary | string (2000)? | From the commit, or written by an administrator |

**Indexes:** `LegalDocumentId`; `EffectiveFrom`; `CommitSha`.

## ConsentRecord

One signature. Database triggers `prevent_consent_record_update` and `prevent_consent_record_delete` refuse every change.

**Table:** `consent_records`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | Users.User (scalar only); the account that signed, also after a merge |
| DocumentVersionId | Guid | FK to `consent_document_versions`, restrict |
| ConsentedAt | Instant | |
| IpAddress | string (45) | |
| UserAgent | string (1024) | Cut to 500 characters. Test personas carry `DevPersonaSeeder` |
| ContentHash | string (64) | SHA-256 of the exact Spanish text |
| ExplicitConsent | bool | |

**Constraints:** unique on `(UserId, DocumentVersionId)`.

**Indexes:** `UserId`; `DocumentVersionId`; `ConsentedAt`; `(UserId, ExplicitConsent, ConsentedAt)`.

## ConsentReview

**Table:** `consent_reviews`

| Property | Type | Notes |
|----------|------|-------|
| UserId | Guid | PK; Users.User (scalar only) |
| Status | `ConsentCheckStatus`? (string 20) | Null until everything is signed |
| CheckedAt | Instant? | Last clear or flag |
| CheckedByUserId | Guid? | Users.User (scalar only) |
| Notes | string (4000)? | |
| IsApproved | bool | True once cleared, false when flagged or rejected |
| RejectionReason | string (4000)? | Shown to the rejected person |
| RejectedAt | Instant? | Set means rejected |
| RejectedByUserId | Guid? | Users.User (scalar only) |
| UpdatedAt | Instant | |

## ConsentReminder

**Table:** `consent_reminders`

| Property | Type | Notes |
|----------|------|-------|
| UserId | Guid | PK; Users.User (scalar only) |
| LastSentAt | Instant | Last reminder sent; the cooldown counts from it |

## HoldName

**Table:** `consent_hold_names`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Name | string (256) | Free text, matched by whole words; not linked to an account |
| Note | string (1000)? | Shown to Admins only |
| AddedAt | Instant | |

## NameCheck

The model's last answer about one person's legal name.

**Table:** `consent_name_checks`

| Property | Type | Notes |
|----------|------|-------|
| UserId | Guid | PK; Users.User (scalar only) |
| Name | string (600) | The name as it was sent; the answer counts only while it is still the person's name |
| Reason | string (200)? | Why the name looks made up; null means nothing odd |
| CheckedAt | Instant | |

## Enums

Stored as strings.

| Enum | Values |
|------|--------|
| ConsentCheckStatus | Pending, Cleared, Flagged |
