# Calendar — Language

What teams put on the calendar, and the feed that puts a human's own commitments in their calendar app. Settled in the 2026-12-23 terminology grill. Shared words live in the root [`CONTEXT.md`](../../../../CONTEXT.md).

## Events

Example: Kitchen adds "Planning call", every Tuesday.

**Calendar event**:
Something a team puts on the calendar, once or repeating ("Planning call"). Calendar's own pages say "event"; everywhere else says "calendar event", because Event alone means the yearly event.

**Repeating event**:
A calendar event that happens on more than one date, under one repeat rule. Editing it changes every date except those changed on their own.
_Avoid_: series, recurring event, parent event

**Date**:
One day a repeating calendar event happens on (Tuesday the 5th). It can be changed or cancelled without touching the others.
_Avoid_: occurrence (on screens), instance

**Delete** / **Cancel**:
Delete removes the whole calendar event. Cancel takes out one date of it.

**Repeat rule**:
What sets the dates of a repeating calendar event ("every Tuesday until June").
_Avoid_: recurrence, RRULE (on screens)

**Team** (of a calendar event):
The team it belongs to.
_Avoid_: owning team (on screens)

**Item**:
Anything shown on the community calendar or in an iCal feed: a calendar event, or something another section put there, such as a workgroup's **meeting** or a General **Assembly**. Those keep their own names, are never called calendar events, and are changed on their own pages.
_Avoid_: community item, contribution

## Views

**Community calendar**:
The calendar everyone shares. The menu and the page say "Calendar"; the full name is for telling it apart from the iCal feed.

**Month** / **List** / **Upcoming**:
A month as a grid; the same month day by day; what comes next from today.
_Avoid_: Grid, Agenda

## iCal feed

**iCal feed**:
A human's own commitments, sent to the calendar app they already use. It holds no calendar events.
_Avoid_: personal feed, calendar subscription

**Feed link**:
The private address of a human's iCal feed. Anyone who has it can read the feed. Replacing it stops the old one.
_Avoid_: feed URL, feed address, feed token
