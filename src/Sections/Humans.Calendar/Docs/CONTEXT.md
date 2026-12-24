# Calendar — Language

What teams put on the calendar, and the feed that puts a human's own commitments in their calendar app. Settled in the 2026-12-23 terminology grill. Shared words live in the root [`CONTEXT.md`](../../../../CONTEXT.md).

## Events

Example: Kitchen adds "Planning call", every Tuesday.

**Calendar event**:
Something a **Team** puts on the **Community calendar**, once or repeating. Calendar's own pages say "event"; everywhere else says "calendar event", because Event alone means the yearly event.

**Repeating event**:
A **Calendar event** that happens on more than one **Date**.
_Avoid_: series, parent event

**Date**:
One day a **Repeating event** happens on (Tuesday the 5th).
_Avoid_: occurrence, instance

**Recurrence**:
The pattern that sets the **Dates** of a **Repeating event** ("every Tuesday until June").
_Avoid_: RRULE

**Delete**:
Remove a whole **Calendar event**.

**Cancel**:
Take one **Date** out of a **Repeating event**.

**Team**:
The team a **Calendar event** belongs to.
_Avoid_: owning team

**Item**:
Anything shown on the **Community calendar** or in an **iCal feed**. A workgroup's meeting or a General Assembly is an item, never a **Calendar event**.
_Avoid_: community item, contribution

## Views

**Community calendar**:
The calendar everyone shares. The menu says "Calendar".

**Month** / **List** / **Upcoming**:
The three views of the **Community calendar**: a month as a grid, the same month day by day, and what comes next from today.
_Avoid_: Grid, Agenda

## iCal feed

**iCal feed**:
One human's own **Items**, sent to the calendar app they already use. It holds no **Calendar events**.
_Avoid_: personal feed

**Feed link**:
The private address of a human's **iCal feed**.
_Avoid_: feed URL, feed token
