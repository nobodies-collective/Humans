<!-- freshness:triggers
  src/Sections/Humans.Users/Domain/**
  src/Sections/Humans.Users/Data/Configurations/**
  src/Humans.Base/Users/User.cs
  src/Humans.Base/Users/UserEmail.cs
  src/Humans.Base/Users/UserState.cs
  src/Humans.Base/Users/ContactSource.cs
  src/Humans.Base/Users/ContactFieldType.cs
  src/Humans.Base/Users/ContactFieldVisibility.cs
  src/Humans.Base/Users/LanguageProficiency.cs
-->
<!-- freshness:flag-on-change
  The tables Users owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Users data model

The rules are in [Users.md](Users.md). `User` and `UserEmail` are declared in Base; everything else is internal to the section.

## User

One account. Extends ASP.NET's `IdentityUser<Guid>`.

**Table:** `users`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Email | string? | Computed from the loaded `UserEmails`: a confirmed one, primary first. The stored column is an old Identity value, read through `IdentityEmailColumn` |
| BurnerName | string? (256) | The name shown |
| FirstName, LastName | string? (256) | Legal name; private |
| DisplayName | string (256) | Obsolete Identity column; only scrubbed and exported |
| PreferredLanguage | string (10) | Language of pages and emails; default `en` |
| HighContrast | bool? | Black-and-white display; null follows the device. A display choice, never a statement about eyesight |
| CreatedAt | Instant | |
| LastSignInAt | Instant? | Null while an imported contact has never signed in |
| ContactSource | ContactSource? | Where the account was imported from; null when self-registered |
| ExternalSourceId | string? (256) | Id in that source |
| DeletionRequestedAt | Instant? | |
| DeletionScheduledFor | Instant? | The request plus the grace period |
| DeletionEligibleAfter | Instant? | End of the ticket hold |
| MergedToUserId | Guid? | Self-FK (`OnDelete: Restrict`); set on a merged-away account |
| MergedAt | Instant? | |
| State | UserState | Stored as string (50), default `Bare` |
| MarkedFakeAt | Instant? | Set when the account is not a real person |

`GoogleEmail` is mapped as a shadow property that nothing uses, so EF keeps its column.

**Indexes:** `Email`; `(ContactSource, ExternalSourceId)` where the id is set; `MergedToUserId` where set.

## SignupReminder

The last reminder sent to somebody who never finished signing up. It counts only while it is later than their last sign-in. Removed when a deletion is cancelled, and when the account is erased or merged away.

**Table:** `user_signup_reminders`

| Property | Type | Notes |
|----------|------|-------|
| UserId | Guid | PK, FK → User (Cascade) |
| Stage | SignupReminderStage | `First`, `Second` or `FinalWarning`; stored as string (50) |
| SentAt | Instant | |

## SignupReminderSettings

One row, made on the first save; until then the defaults apply. Days since the last sign-in.

**Table:** `user_signup_reminder_settings`

| Property | Type | Notes |
|----------|------|-------|
| Id | int | PK, always 1 |
| FirstReminderDays | int | Default 7 |
| SecondReminderDays | int | Default 30 |
| FinalWarningDays | int | Default 55 |
| DeletionDays | int | Default 60; when the deletion is requested, not the erasure |

## Identity tables

`user_claims`, `user_logins`, `user_tokens`, `roles`, `user_roles`, `role_claims`: ASP.NET Identity's own tables, managed through `UserManager` and `SignInManager`. `user_logins` ties a Google login to its account.

## UserEmail

One email address of one account.

**Table:** `user_emails`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | FK → User (Cascade) |
| Email | string (256) | |
| IsVerified | bool | Confirmed by its owner |
| IsPrimary | bool | Receives our mail; column `IsNotificationTarget` |
| Provider | string? (64) | The login provider this row is linked to, such as `Google` |
| ProviderKey | string? (256) | The provider's stable id for the person; survives a rename of the address |
| Visibility | ContactFieldVisibility? | Stored as string (50); null hides the address |
| VerificationSentAt | Instant? | Drives the wait before adding another address |
| CreatedAt, UpdatedAt | Instant | |

**Indexes:** `UserId`; unique `Email` where confirmed.

## Profile

What a human tells us about themselves. The names are on `User`.

**Table:** `user_profiles`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | FK → User (Cascade); unique |
| City | string? (256) | |
| CountryCode | string? (2) | ISO 3166-1 alpha-2 |
| Latitude, Longitude | double? | For the map |
| PlaceId | string? (512) | Google Places id |
| Bio | string? (4000) | |
| Pronouns | string? (100) | |
| DateOfBirth | LocalDate? | Day and month only; the year is always 4 |
| EmergencyContactName | string? (256) | |
| EmergencyContactPhone | string? (50) | |
| EmergencyContactRelationship | string? (100) | |
| MedicalConditions | string? (4000) | Health data (GDPR Art. 9); not in the cache |
| ProfilePictureContentType | string? (100) | Null means no picture |
| ProfilePictureStorageKey | string? (300) | The file under `uploads/profile-pictures/` |
| ContributionInterests | string? | Shown on the profile |
| BoardNotes | string? | Written by the member for the Board |
| AdminNotes | string? (4000) | Never shown to the member on their profile |
| NoPriorBurnExperience | bool | Makes an empty volunteer history acceptable |
| CreatedAt, UpdatedAt | Instant | |

## ContactField

**Table:** `user_contact_fields`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | FK → User (Cascade); indexed |
| FieldType | ContactFieldType | Stored as string (50) |
| CustomLabel | string? (100) | For `Other` |
| Value | string (500) | |
| Visibility | ContactFieldVisibility | Stored as string (50) |
| DisplayOrder | int | The member's own order |
| CreatedAt, UpdatedAt | Instant | |

## VolunteerHistoryEntry

One line of a member's burner CV.

**Table:** `user_volunteer_history_entries`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | FK → User (Cascade); indexed |
| Date | LocalDate | Shown as month and year |
| EventName | string (256) | |
| Description | string? (2000) | |
| CreatedAt, UpdatedAt | Instant | |

## ProfileLanguage

**Table:** `user_profile_languages`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | FK → User (Cascade); indexed |
| LanguageCode | string (10) | ISO 639-1 |
| Proficiency | LanguageProficiency | Stored as string (50): `Basic`, `Conversational`, `Fluent`, `Native` |

## ErasedAddress

One address of an erased account, with nothing that ties it back to the account.

**Table:** `erased_addresses`

| Property | Type | Notes |
|----------|------|-------|
| Fingerprint | byte[32] | PK; SHA-256 of a fixed prefix and the normalized address |
| ErasedOn | LocalDate | |

Confirmed addresses and the old `users.Email` value are recorded. Unconfirmed addresses, `@nobodies.team` mailboxes, `.local` addresses and those of fake accounts are not.

## AccountMergeRequest

Old merge requests, from when an admin had to approve a merge. Nothing creates new rows.

**Table:** `user_account_merge_requests`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| TargetUserId, SourceUserId | Guid | FK → User (Cascade); the survivor and the merged-away account |
| Email | string (256) | The shared address |
| PendingEmailId | Guid | The unconfirmed address row on the target |
| Status | AccountMergeRequestStatus | Stored as string (50): `Pending`, `Accepted`, `Rejected` |
| CreatedAt, ResolvedAt | Instant, Instant? | |
| ResolvedByUserId | Guid? | FK → User (SetNull) |
| AdminNotes | string? (4000) | |

**Indexes:** `Status`, `TargetUserId`, `SourceUserId`.

## UserState

| Value | Int | Description |
|-------|-----|-------------|
| Bare | 0 | Names missing; sent to onboarding |
| Active | 1 | Full access |
| DeletePending | 2 | Waiting to be erased; can cancel |
| Suspended | 3 | Required consents missing |
| Rejected | 4 | Signup rejected |
| Deleted | 5 | Erased |
| Merged | 6 | Folded into another account |
| AdminSuspended | 7 | Suspended by an admin |

## ContactFieldVisibility

Lower is more private; access checks compare the numbers.

| Value | Int | Description |
|-------|-----|-------------|
| BoardOnly | 0 | Board, Admin, Teams Admin, Consent Admin |
| CoordinatorsAndBoard | 1 | Also every coordinator |
| MyTeams | 2 | Also members who share a team with the owner |
| AllActiveProfiles | 3 | Every active member |

## ContactFieldType

`Phone`, `Signal`, `Telegram`, `WhatsApp`, `Discord`, `Other`. `Email` is retired: old rows are read-only.

## ContactSource

`Manual`, `MailerLite`, `TicketTailor`.
