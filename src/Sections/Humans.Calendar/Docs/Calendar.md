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

Calendar shows each member what is happening for them and when: public events, their teams' events, their workgroups' meetings, their shifts and their favourites. The same calendar comes to the calendar app they already use, as an iCal feed.

**What good looks like.** A member looks in one place and sees everything that concerns them at the right local time. A team can publish or correct an event in a minute, without asking an admin. A shift signup or a favourited event reaches the member's phone by itself.

**Deliberate choices.** Any signed-in member may add, change or delete any team's event; the audit log is the safeguard, not permissions. The exception is making an event public, because that puts it on everyone's calendar. The page and the iCal feed are one calendar with one source. Other sections put their own dates into it, and Calendar only shows them.

**Out of scope.** Invitations, replies and reminders. Shifts, the event programme, workgroup meetings and assemblies are managed in their own sections.

What members do here is in the [use cases](features/community-calendar.md).

## Invariants

- **Calendar-7.** Every calendar event belongs to a team, public ones too.
- **Calendar-3.** The feed link's secret never appears in the audit log or in a data export.
- **Calendar-26.** Any member may add, change or delete any team's event; the audit log is the safeguard.
- **Calendar-29.** A public event is on everyone's calendar. Only the team's coordinators or the Board can make one public.
- **Calendar-30.** Any other event is on the calendars of the people on that team, or on one of its sub-teams, and of whoever favourites it.
- **Calendar-31.** General Assemblies are only on the calendars of the association: Asociados, Colaboradores and the Board.
- **Calendar-27.** The iCal feed holds all of My calendar. The page's checkboxes never change it.
- **Calendar-32.** A repeating event ends within six months. Older ones without an end run until someone edits them.
- **Calendar-28.** Other sections bring their own dates; Calendar only shows them.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in member | See every event, on My calendar or on its team's calendar. Favourite any event. Create, edit or delete an event of any team, and change or cancel one date. Create their own feed link and replace it |
| The team's coordinators, a department's coordinators for its sub-teams, Board, Admin | Make that team's event public, or no longer public |
| Anyone with a feed link | Read that feed |
| UsersAdmin, Board, Admin | On a member's admin page: see the items in their feed and whether they have a feed link |

## Concepts

The words people see are in the [glossary](CONTEXT.md). The code adds:

- **Occurrence**: the code's name for one date of a repeating event.
- **Changed occurrence**: one date that was moved, edited or cancelled on its own.
- **All-day event**: covers whole dates, with no time and no time zone.
- **Contributor**: another section that puts its dates on My calendar and the iCal feed.

## Triggers

- **When another section cannot deliver its dates**, an iCal feed fails as a whole, so that commitments never silently disappear from someone's phone. The page leaves out only that section's dates.

## Architecture

**Owning services:** `CalendarService` (events), `CachingCalendarService` (cache in front of it), `ICalFeedService` (puts My calendar together, for the page and the feed), `CalendarFavouriteService` (favourites), `CalendarFeedTokenService` (feed links, export, erasure, merge)
**Owned tables:** `calendar_events`, `calendar_event_exceptions`, `calendar_event_favourites`, `calendar_feed_tokens`
**Caching:** every event that is not deleted, with its changed occurrences, is held in memory; changing an occurrence refreshes its event.

| Public interface | For |
|---|---|
| `ICalendarFeedContributor` | Sections that put dates on My calendar |
| `IICalFeedService` | Reading what is on one member's calendar |
| `ICalendarEventForm` | Sections that reuse the event form |

What the code does on purpose, and a change could easily break:

- **The recurrence library, Ical.Net, accepts rules it should not**: it ignores an end date it cannot read, so `CalendarRecurrenceRules` checks every rule on save.
- **A timed repeating event ends at the end of its last day, local time.** A plain date would drop the last occurrence.
- **The repeat rule's end limits when occurrences start, not when they end.** A window search has to add the event's length.
- **When the clocks go back, an hour happens twice.** Expansion looks slightly past the window and then compares exact instants.
- **Old all-day events are stored as instants.** They are read as dates in their own time zone, and converted when next saved.
- **Changed occurrences of a deleted event still hold their unique index**, so writes look past the query filter.
- **In a feed, a meeting link goes into the description and an empty location too**, because many calendar apps ignore the link field.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
