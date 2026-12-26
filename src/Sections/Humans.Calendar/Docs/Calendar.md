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

### Personal feed

- **Calendar-1.** A human has at most one personal feed, and none until they create it.
- **Calendar-2.** Creating a personal feed again never changes its address.
- **Calendar-20.** Replacing the address of a personal feed stops the old address at once.
- **Calendar-3.** The feed's secret never appears in the audit log or in a data export.
- **Calendar-4.** Erasing a human's data deletes their personal feed.
- **Calendar-21.** Merging two accounts deletes the personal feed of the merged-away account and leaves the feed of the surviving account alone.

### Personal data in events

- **Calendar-5.** A personal data export lists every event and occurrence change the person created, including deleted events.
- **Calendar-6.** Erasing a human's data keeps the calendar events they created, because an event is a team's schedule.
- **Calendar-22.** A calendar event whose creator was erased shows its creator as a deleted user.

### Events

- **Calendar-7.** Every calendar event belongs to one team, which must be active and not hidden when the event is saved.
- **Calendar-23.** When the team of a calendar event is no longer active or is hidden, the edit page still shows that team, and the member must choose another one.
- **Calendar-8.** An event form requires an all-day choice, a repeat choice and a time zone for timed events.
- **Calendar-9.** A timed event or occurrence never ends before it starts.
- **Calendar-24.** An all-day event covers at least one whole day.
- **Calendar-10.** An all-day event falls on the same dates for every viewer, whatever their time zone.
- **Calendar-11.** A repeating timed event keeps its local clock time when the clocks change.
- **Calendar-12.** An all-day event cannot repeat more often than daily.
- **Calendar-13.** A repeat rule Humans cannot read is refused when the event is saved; it never becomes a series without an end.
- **Calendar-14.** A deleted event, with all its occurrences, disappears from every calendar page.

### Single occurrences

- **Calendar-15.** Only an occurrence that the series produces, or one already changed or cancelled, can be changed or cancelled.
- **Calendar-16.** Anything left blank on a changed occurrence follows the series.
- **Calendar-25.** Clearing every change on an occurrence makes it follow the series again, even if it was cancelled.
- **Calendar-17.** A series with changed or cancelled occurrences cannot switch between all-day and timed.
- **Calendar-18.** An edit to a series that would leave a changed occurrence with impossible times is refused, and nothing is saved.
- **Calendar-19.** When a new repeat rule drops an occurrence, that occurrence disappears, unless someone had moved it to another start.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in member | See every event. Create, edit or delete an event of any team, and change or cancel one occurrence. Create their own feed and replace its address |
| Anyone with a feed's address | Read that feed |
| UsersAdmin, Board, Admin | No extra calendar rights. On a member's admin page: see the items in their feed and whether they have one |

## Negative Access Rules

- Someone who is not signed in **cannot** see the calendar.
- The address of a personal feed **cannot** open anything except that feed.
- An admin or any other member **cannot** see or replace another member's feed address.
- A wrong feed address **cannot** be told apart from one that never existed: both give a plain 404, as do deleted and merged-away accounts.

## Concepts

- **Event**: something a team puts on the calendar, once or as a series.
- **Series**: an event with a repeat rule (RFC 5545), which produces **occurrences**.
- **Changed occurrence**: one date of a series that was moved, edited or cancelled on its own.
- **All-day event**: covers whole dates, with no time and no time zone.
- **Personal feed**: a secret address a member adds to their calendar app. It lists their shifts, favourited events, workgroup meetings and general assemblies.
- **Contributor**: another section that puts its dates into the shared calendar, the personal feeds, or both.

## Triggers

- **Every change to a calendar event or occurrence, and creating or replacing a feed address,** writes an audit entry.
- **When another section cannot deliver its dates**, the shared calendar leaves out that section's items and shows the rest.
- **When another section cannot deliver its dates**, a personal feed fails as a whole, so that commitments never silently disappear from someone's phone.

## Architecture

**Owning services:** `CalendarService` (events), `CachingCalendarService` (cache in front of it), `CalendarFeedTokenService` (feed addresses, export, erasure, merge), `ICalFeedService` (builds the feed)
**Owned tables:** `calendar_events`, `calendar_event_exceptions`, `calendar_feed_tokens`
**Caching:** every event that is not deleted, with its changed occurrences, is held in memory; changing an occurrence refreshes its event.

The `my_calendar` tool lists commitments in the requested upcoming window. A repeating series appears once, with its rule, only when an occurrence overlaps that window.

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
