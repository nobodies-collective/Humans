<!-- freshness:triggers
  src/Sections/Humans.Events/Domain/**
  src/Sections/Humans.Events/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Events owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Events data model

The rules are in [Events.md](Events.md).

## Event

One entry in the guide.

**Table:** `events`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Title | string | max 80 |
| Description | string | max 450 |
| CategoryId | Guid | FK → EventCategory |
| CampId | Guid? | Camps.Camp (scalar only); null for individual events |
| GuideSharedVenueId | Guid? | FK → EventVenue; null for barrio events |
| SubmitterUserId | Guid | Users.User (scalar only) |
| EventSettingsId | Guid? | Settings' event (scalar only); null only on old rows, which the guide leaves out |
| StartAt | Instant | UTC |
| DurationMinutes | int | 15–1440, 1440 = all day; barrio events 15–480 |
| IsRecurring | bool | |
| RecurrenceDays | string? | Days from gate opening, e.g. "0,1,2" |
| LocationNote | string? | max 120 |
| Host | string? | max 40 |
| PriorityRank | int? | 1–100, lower goes first; null = unranked |
| Status | EventStatus | See below; max 30 |
| SubmittedAt | Instant | Set again when an approved event is resubmitted |
| LastUpdatedAt | Instant | |

### EventStatus

Stored as text.

| Value | Meaning |
|-------|-------------|
| Draft | Not sent in; no page creates one |
| Pending | Waiting for a moderator |
| Approved | In the guide |
| Rejected | Refused, with a reason |
| ResubmitRequested | Sent back for edits, with a reason |
| Withdrawn | Taken out by its submitter or a moderator |

## EventModerationAction

What a moderator did to an entry. Rows are never changed.

**Table:** `event_moderation_actions`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| GuideEventId | Guid | FK → Event (restrict) |
| ActorUserId | Guid | Users.User (scalar only) |
| Action | EventModerationActionType | Approved, Rejected, ResubmitRequested, Edited or Withdrawn |
| Reason | string? | max 500 |
| CreatedAt | Instant | |

## EventGuideSettings

One row: which event the guide shows, and when submissions are open.

**Table:** `event_guide_settings`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| EventSettingsId | Guid | The event the guide shows; Settings' event (scalar only), unique |
| SubmissionWindow | OpenWindow | Columns `SubmissionOpenAt`, `SubmissionCloseAt` and `SubmissionOverride` (null = the dates decide) |
| GuidePublishAt | Instant | Not used |
| MaxPrintSlots | int | 0–10,000 entries in the print guide; 0 = no limit |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

## EventSectionSettings

One row, from the first save on: when the whole section is open.

**Table:** `event_section_settings`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| OpenWindow | OpenWindow | Columns `OpensAt`, `ClosesAt` and `Override`, all optional |
| UpdatedAt | Instant | |

## EventCategory

**Table:** `event_categories`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Name | string | max 60 |
| Slug | string | max 60; unique |
| IsSensitive | bool | Marks content some people want to avoid |
| IsActive | bool | Can be chosen for new events |
| DisplayOrder | int | |

## EventVenue

A shared place on the site.

**Table:** `event_venues`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Name | string | max 120 |
| Description | string? | max 500 |
| LocationDescription | string? | max 120 |
| IsActive | bool | Can be chosen for new events |
| DisplayOrder | int | |

## EventFavourite

An entry a member saved.

**Table:** `event_favourites`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | Users.User (scalar only) |
| GuideEventId | Guid | FK → Event |
| DayOffset | int? | Day from gate opening for one repeat; null = the whole event |
| CreatedAt | Instant | |

**Indexes:** unique `(UserId, GuideEventId, DayOffset)`, `NULLS NOT DISTINCT`

## EventPreference

The categories a member does not want to see.

**Table:** `event_preferences`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | Users.User (scalar only); unique |
| ExcludedCategorySlugs | string | JSON array of category slugs, max 1000 |
| UpdatedAt | Instant | |
