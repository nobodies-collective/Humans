<!-- freshness:triggers
  src/Sections/Humans.Calendar/Domain/**
  src/Sections/Humans.Calendar/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Calendar owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Calendar data model

The rules are in [Calendar.md](Calendar.md).

## CalendarEvent

One event, or a repeating series. Soft-deleted through `DeletedAt`, which a global query filter hides.

**Table:** `calendar_events`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Title | string (200) | Required |
| Description | string (4000) | Optional |
| Location | string (500) | Optional |
| LocationUrl | string (2000) | Optional |
| OwningTeamId | Guid | Teams.Team (scalar only) |
| StartUtc | Instant? | Required for timed events; null on date-based all-day writes |
| EndUtc | Instant? | Required for timed events; null on date-based all-day writes |
| StartDate | LocalDate? | First all-day date, inclusive |
| EndDateExclusive | LocalDate? | All-day end date, exclusive |
| RecurrenceUntilDate | LocalDate? | All-day recurrence upper date bound; null for open-ended or legacy rows |
| IsAllDay | bool | All-day event |
| IsPublic | bool? | On everyone's calendar. Null (older rows) is not public |
| RecurrenceRule | string (500)? | RFC 5545 RRULE (no `RRULE:` prefix). Null = single event |
| RecurrenceTimezone | string (100)? | IANA TZ for timed recurrences; all-day recurrence is date-only |
| RecurrenceUntilUtc | Instant? | The rule's end, stored for the window prefilter |
| CreatedByUserId | Guid | Users.User (scalar only) |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |
| DeletedAt | Instant? | Soft delete; global query filter excludes non-null |

**Indexes:** `(OwningTeamId, StartUtc)`, `(StartUtc, RecurrenceUntilUtc)`.

**Aggregate-local navs:** `CalendarEvent.Exceptions`.

## CalendarEventException

One changed or cancelled occurrence of a series. Hidden with its deleted event; removed when the event row is.

**Table:** `calendar_event_exceptions`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| EventId | Guid | FK → CalendarEvent (`OnDelete: Cascade`) |
| OriginalOccurrenceStartUtc | Instant? | Unmodified timed occurrence start |
| OriginalOccurrenceDate | LocalDate? | Unmodified all-day occurrence date |
| OverrideStartDate | LocalDate? | All-day replacement start |
| OverrideEndDateExclusive | LocalDate? | All-day replacement exclusive end |
| IsCancelled | bool | If true, occurrence is dropped during expansion |
| OverrideStartUtc | Instant? | |
| OverrideEndUtc | Instant? | |
| OverrideTitle | string (200)? | |
| OverrideDescription | string (4000)? | |
| OverrideLocation | string (500)? | |
| OverrideLocationUrl | string (2000)? | |
| CreatedByUserId | Guid | Users.User (scalar only) |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

**Indexes:** unique `(EventId, OriginalOccurrenceStartUtc)` for timed identities and unique `(EventId, OriginalOccurrenceDate)` for all-day identities.

## CalendarEventFavourite

One event a member put on their own calendar. The whole event, with every date. Removed when the event row or the account is.

**Table:** `calendar_event_favourites`

| Property | Type | Notes |
|----------|------|-------|
| UserId | Guid | PK with EventId; Users.User (scalar only) |
| EventId | Guid | FK → CalendarEvent (`OnDelete: Cascade`) |

## CalendarFeedToken

The secret of one member's personal feed. One row per member, only once they create the feed.

**Table:** `calendar_feed_tokens`

| Property | Type | Notes |
|----------|------|-------|
| UserId | Guid | PK; Users.User (scalar only) |
| Token | Guid | The secret in the feed's address |
