<!-- freshness:triggers
  src/Sections/Humans.Campaigns/Domain/**
  src/Sections/Humans.Campaigns/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Campaigns owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Campaigns data model

The rules are in [Campaigns.md](Campaigns.md).

Ids of members are scalar: no table has a foreign key or navigation property to another section.

## Campaign

**Table:** `campaigns`

| Property | Type | Purpose |
|----------|------|---------|
| Id | Guid | PK |
| Title | string | Campaign display name |
| Description | string? | Optional description |
| EmailSubject | string | Subject line template (supports `{{Code}}` and `{{Name}}`) |
| EmailBodyTemplate | string | Markdown body template (supports `{{Code}}` and `{{Name}}`) |
| ReplyToAddress | string? | Optional Reply-To header for campaign emails |
| Status | CampaignStatus | Draft / Active / Completed |
| CreatedAt | Instant | When created |
| CreatedByUserId | Guid | The human who created it |

## CampaignCode

**Table:** `campaign_codes`

| Property | Type | Purpose |
|----------|------|---------|
| Id | Guid | PK |
| CampaignId | Guid | FK → Campaign |
| Code | string | The code value (unique per campaign) |
| ImportOrder | int | Import sequence within the campaign; codes are handed out in this order |
| ImportedAt | Instant | When imported |
| SpentAt | Instant? | When the code's grant was deleted by an erasure or a merge; such a code is never handed out again |

**Index:** unique `(CampaignId, Code)`.

## CampaignGrant

**Table:** `campaign_grants`

| Property | Type | Purpose |
|----------|------|---------|
| Id | Guid | PK |
| CampaignId | Guid | FK → Campaign |
| CampaignCodeId | Guid | FK → CampaignCode (unique — one grant per code) |
| UserId | Guid | The human who holds the code |
| AssignedAt | Instant | When assigned |
| LatestEmailStatus | EmailOutboxStatus? | Not written; old grants' last status, included in the data export. Kept until a drop is approved |
| LatestEmailAt | Instant? | Not written or read. Kept until a drop is approved |
| RedeemedAt | Instant? | Not written; when an old grant was redeemed. Null means no redemption was recorded |

**Indexes:** unique `CampaignCodeId` (one grant per code); unique `(CampaignId, UserId)` (one grant per human per campaign); `UserId`.

## CampaignStatus

| Value | Description |
|-------|-------------|
| Draft | Being set up; nothing can be sent |
| Active | Waves can be sent |
| Completed | Campaign closed |

Stored as a string.
