<!-- freshness:triggers
  src/Sections/Humans.Email/Domain/**
  src/Sections/Humans.Email/Data/EmailOutboxMessageConfiguration.cs
  src/Sections/Humans.Email/Data/EmailDailySendCountConfiguration.cs
  src/Sections/Humans.Email/Data/CommunicationPreferenceConfiguration.cs
  src/Sections/Humans.Email/Data/NewsletterSignupConfiguration.cs
  src/Sections/Humans.Email/Contracts/MessageCategory.cs
-->
<!-- freshness:flag-on-change
  The tables Email owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Email data model

The rules are in [Email.md](Email.md).

Ids of members are scalar: no table has a foreign key or navigation property to another section.

## EmailOutboxMessage

**Table:** `email_outbox_messages`

| Property | Type | Purpose |
|----------|------|---------|
| Id | Guid | PK |
| RecipientEmail | string | Delivery address |
| RecipientName | string? | Display name, max 256 characters |
| Subject | string | Email subject line |
| HtmlBody | string | Rendered HTML body |
| PlainTextBody | string? | Plain-text alternative, with the same unsubscribe link as the HTML |
| TemplateName | string | Template identifier used to render this message |
| UserId | Guid? | The recipient the sender named; null when no account stands behind the address |
| CampaignGrantId | Guid? | Not written or read; old rows only. Kept until a drop is approved |
| ReplyTo | string? | Reply-To header value |
| ExtraHeaders | string? | JSON-encoded additional headers (e.g., `List-Unsubscribe`, `Feedback-ID`) |
| Urgent | bool? | Picked ahead of other mail; null means not urgent |
| Status | EmailOutboxStatus | Queued / Sent / Failed |
| CreatedAt | Instant | When queued |
| PickedUpAt | Instant? | When the current run picked it up; cleared when the attempt ends |
| SentAt | Instant? | When the mail server accepted it |
| RetryCount | int | Failed attempts; an Admin retry resets it |
| LastError | string? | Last delivery error message |
| NextRetryAt | Instant? | Earliest time for next retry attempt |

**Indexes:**
- `(SentAt, RetryCount, NextRetryAt, PickedUpAt)` — the processor's scan.
- `UserId` — per-human outbox views.
- `CampaignGrantId` — kept with its unused column.

## EmailDailySendCount

**Table:** `email_daily_send_counts`. Never purged, so send totals outlive the outbox rows.

| Property | Type | Purpose |
|----------|------|---------|
| Date | LocalDate | UTC calendar day (part of the composite PK) |
| TemplateName | string | Template identifier (part of the composite PK) |
| SentCount | int | Sends that succeeded on this UTC day for this template |
| FailedCount | int | Send attempts that failed on this UTC day for this template |

**Composite PK:** `(Date, TemplateName)`. **Index:** `Date` — the dashboard's rolling-window scan.

## CommunicationPreference

**Table:** `email_communication_preferences`

| Property | Type | Purpose |
|----------|------|---------|
| Id | Guid | PK |
| UserId | Guid | The member |
| Category | MessageCategory | Stored as string (max 50) |
| OptedOut | bool? | true = no email for this category; null (old rows) = the category's default |
| InboxEnabled | bool | true = informational in-app notifications in this category show |
| UpdatedAt | Instant | Last change |
| UpdateSource | string (100) | Which channel changed it: `Profile` (own page), `Guest` (signed in on the guest page), `MagicLink` (unsubscribe link, no session), `OneClick` (mail client button), `MailerLiteSync` (import), `TicketCheckout` (opting in while buying a ticket), `NewsletterSignup` (confirmed newsletter signup), and `Default` or `DataMigration` on old rows |
| SubscribedAt | Instant? | First opt-in; never overwritten while non-null |

**Unique index:** `(UserId, Category)`.

## NewsletterSignup

**Table:** `email_newsletter_signups`. One row per confirmed signup: what was asked for, and the evidence of consent. Until then the request exists only inside the emailed link.

| Property | Type | Purpose |
|----------|------|---------|
| Id | Guid | PK; set in the confirmation link, so a link counts once |
| UserId | Guid | The contact or member the address belongs to |
| Categories | MessageCategory[] | The boxes ticked, stored as names |
| RequestedAt | Instant | When the form was sent in; the link counts its 7 days from here |
| RequestIpAddress, RequestUserAgent | string (45, 500) | Where the form was sent from |
| ConfirmedAt | Instant | When Confirm was pressed |
| ConfirmIpAddress, ConfirmUserAgent | string (45, 500) | Where it was confirmed from |

**Index:** `UserId`.

## MessageCategory

| Value | Int | Description |
|-------|-----|-------------|
| System | 0 | Critical account/consent/security notifications. Always on. |
| ~~EventOperations~~ | 1 | Deprecated: became VolunteerUpdates and TeamUpdates. Kept because old rows store the name. |
| ~~CommunityUpdates~~ | 2 | Deprecated: replaced by FacilitatedMessages. Kept because old rows store the name. |
| Marketing | 3 | Mailing list, promotions. Default: off. |
| Governance | 4 | Board voting, tier applications, role assignments, onboarding reviews. Default: on. |
| CampaignCodes | 5 | Discount codes, grants, campaign redemption codes. Always on. |
| FacilitatedMessages | 6 | Messages from one member, or a team, to a member, relayed through Humans. Default: on. |
| Ticketing | 7 | Purchase confirmations, event info. Default: on. Locked on for a member with a matched ticket order. |
| VolunteerUpdates | 8 | Shift changes, schedule updates, volunteer notifications. Default: on. |
| TeamUpdates | 9 | Drive permissions, team member adds/removes. Default: on. |

Stored as a string, and carried in unsubscribe links.

## EmailOutboxStatus

| Value | Description |
|-------|-------------|
| Queued | Awaiting delivery |
| Sent | Accepted by the mail server, which does not prove delivery |
| Failed | Last attempt failed; may still retry until `RetryCount` reaches `OutboxMaxRetries` |

Stored as a string. There is no "permanently failed" or "sending" status: `RetryCount` and `NextRetryAt` say whether a row will be tried again, and `PickedUpAt` marks one in flight.

## Setting

`IsEmailSendingPaused` holds the pause switch. Email owns its meaning; the Settings section stores it in `settings_system_values`.
