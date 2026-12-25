<!-- freshness:triggers
  src/Sections/Humans.Notifications/Domain/**
  src/Sections/Humans.Notifications/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Notifications owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Notifications data model

The rules are in [Notifications.md](Notifications.md).

Ids of members are scalar: no table has a foreign key or navigation property to another section.

## Notification

**Table:** `notifications`

| Property | Type | Purpose |
|----------|------|---------|
| Id | Guid | PK |
| Title | string (200) | Display title |
| Body | string (2000)? | Optional body text |
| ActionUrl | string (500)? | Optional URL for the action button |
| ActionLabel | string (max 50)? | Button label; stored, but no page shows it |
| Priority | NotificationPriority | Enum stored as string (50): `Normal`/`High`/`Critical` |
| Source | string (50) | The sending section's stored name for this kind of alert; never renamed, only retired |
| SourceKey | string (128)? | Required for prompts. Source and key identify the owner’s action |
| Class | NotificationClass | Enum stored as string (50): `Informational`/`Actionable` |
| TargetGroupName | string (100)? | Marks an old broadcast row; never shown to anyone |
| CreatedAt | Instant | When emitted |
| ResolvedAt | Instant? | When its source ended it |
| ResolvedByUserId | Guid? | Who ended it |

**Indexes:** `(CreatedAt)`.

## NotificationRecipient

**Table:** `notification_recipients`

| Property | Type | Purpose |
|----------|------|---------|
| NotificationId | Guid | FK → Notification (Cascade); part of composite PK |
| UserId | Guid | The recipient; part of composite PK |
| ReadAt | Instant? | Personal read state — set when this user has seen the notification |

**Index:** `UserId`, for the unread count.
