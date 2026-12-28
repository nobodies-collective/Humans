<!-- freshness:triggers
  src/Sections/Humans.Calendar/**
  src/Sections/Humans.Audit/Services/AuditLogService.cs
  src/Sections/Humans.Users.Contracts/UsersPolicies.cs
-->
<!-- freshness:flag-on-change
  Calendar event/recurrence rules, soft-delete, audit-log triggers, and open-edit authorization model — review when Calendar service/entities/controller change.
-->

# Calendar

## Purpose

Calendar shows everyone in the collective what is happening and when. Teams publish their meetings, workshops and gatherings in one shared calendar. Each member can also subscribe to a personal feed, so their own commitments appear in the calendar app they already use.

**What good looks like.** A member looks in one place and sees every team's events at the right local time. A team can publish or correct an event in a minute, without asking an admin. A shift signup or a favourited event reaches the member's phone by itself.

**Deliberate choices.** Any signed-in member may add, change or delete any team's event; the audit log is the safeguard, not permissions. The shared calendar and the personal feed are separate: the feed holds only the member's own commitments, not team events. Other sections put their own dates into one or both, and Calendar only shows them.

**Out of scope.** Invitations, replies and reminders. Shifts, the event programme, workgroup meetings and assemblies are managed in their own sections.

What members do here is in the [use cases](features/community-calendar.md).

## Invariants

- **Calendar-7.** Every event in the shared calendar belongs to a team.
- **Calendar-3.** The feed's secret never appears in the audit log or in a data export.
- **Calendar-26.** Any member may add, change or delete any team's event; the audit log is the safeguard.
- **Calendar-27.** The personal feed holds only the member's own commitments, not team events.
- **Calendar-28.** Other sections bring their own dates; Calendar only shows them.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in member | See every event. Create, edit or delete an event of any team, and change or cancel one occurrence. Create their own feed and replace its address |
| Anyone with a feed's address | Read that feed |
| UsersAdmin, Board, Admin | No extra calendar rights. On a member's admin page: see the items in their feed and whether they have one |

## Concepts

- **Event**: something a team puts on the calendar, once or as a series.
- **Series**: an event with a repeat rule (RFC 5545), which produces **occurrences**.
- **Changed occurrence**: one date of a series that was moved, edited or cancelled on its own.
- **All-day event**: covers whole dates, with no time and no time zone.
- **Personal feed**: a secret address a member adds to their calendar app. It lists their shifts, favourited events, workgroup meetings and general assemblies.
- **Contributor**: another section that puts its dates into the shared calendar, the personal feeds, or both.

## Triggers

- **When another section cannot deliver its dates**, a personal feed fails as a whole, so that commitments never silently disappear from someone's phone.

## Architecture

**Owning services:** `CalendarService` (events), `CachingCalendarService` (cache in front of it), `CalendarFeedTokenService` (feed addresses, export, erasure, merge), `ICalFeedService` (builds the feed)
**Owned tables:** `calendar_events`, `calendar_event_exceptions`, `calendar_feed_tokens`
**Caching:** every event that is not deleted, with its changed occurrences, is held in memory; changing an occurrence refreshes its event.

| Public interface | For |
|---|---|
| `ICalendarFeedContributor` | Sections that put dates into the calendar or the feeds |
| `IICalFeedService` | Reading one member's feed items |
| `ICalendarEventForm` | Sections that reuse the event form |

What the code does on purpose, and a change could easily break:

- **The recurrence library, Ical.Net, accepts rules it should not**: it ignores an end date it cannot read, so `CalendarRecurrenceRules` checks every rule on save.
- **A timed series ends at the end of its last day, local time.** A plain date would drop the last occurrence.
- **The repeat rule's end limits when occurrences start, not when they end.** A window search has to add the event's length.
- **When the clocks go back, an hour happens twice.** Expansion looks slightly past the window and then compares exact instants.
- **Old all-day events are stored as instants.** They are read as dates in their own time zone, and converted when next saved.
- **Changed occurrences of a deleted event still hold their unique index**, so writes look past the query filter.
- **In a feed, a meeting link goes into the description and an empty location too**, because many calendar apps ignore the link field.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
