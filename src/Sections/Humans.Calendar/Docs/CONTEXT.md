# Calendar — Language

What teams put on the calendar, and the feed that puts a human's own commitments in their calendar app. Settled in the December 2026 terminology grill. Not built yet: **My calendar**, **Public events**, **Team events** and **Favourites**; until then the **iCal feed** holds only a human's own commitments. Shared words live in the root [`CONTEXT.md`](../../../../CONTEXT.md).

## Events

Example: Kitchen adds "Planning call", every Tuesday.

**Calendar event**:
Something a **Team** puts on the calendar, once or repeating. Calendar's own pages say "event"; everywhere else says "calendar event", because Event alone means the yearly event.

**Repeating event**:
A **Calendar event** that happens on more than one **Date**.
_Avoid_: series, parent event

**Public event**:
A **Calendar event** that is for everyone, such as a community call. The team's coordinators or the Board make it public.

**Team event**:
A **Calendar event** that is on its **Team** members' calendars. Anyone else can find it on the team's page.

**Favourite**:
An event a human put on **My calendar** themselves, the same way as a workshop in the event guide.

**Date**:
One day a **Repeating event** happens on (Tuesday the 5th).
_Avoid_: occurrence, instance

**Recurrence** (builders only):
The pattern that sets the **Dates** of a **Repeating event**. A person reads it as a sentence: "Recurs every Tuesday".

**RRULE** (builders only):
How a **Recurrence** is stored and sent to iCal. No person ever sees or types one.

**Delete**:
Remove a whole **Calendar event**.

**Cancel**:
Take one **Date** out of a **Repeating event**.

**Team**:
The team a **Calendar event** belongs to.
_Avoid_: owning team

**Item**:
Anything shown on **My calendar** or in an **iCal feed**. A workgroup's meeting or a General Assembly is an item, never a **Calendar event**.
_Avoid_: community item, contribution

**Location**:
The physical place where a **Calendar event** or meeting happens.

**Meeting URL**:
Where to join it online.
_Avoid_: location URL, location link

## Views

**My calendar**:
What one human sees on the Calendar page: **Public events**, **Team events**, their workgroups' meetings, and what is personal: their shifts and **Favourites**. Each kind has a checkbox. A General Assembly has none, and always shows for the association. Hiding a kind changes the page, never the **iCal feed**.
_Avoid_: community calendar

**The association**:
Asociados, Colaboradores and the Board. Only they get General Assemblies on **My calendar**.

**Month** / **List** / **Upcoming**:
The three views of **My calendar**: a month as a grid, the same month day by day, and what comes next from today.
_Avoid_: Grid, Agenda

**Team calendar**:
One team's **Calendar events**.

## iCal feed

**iCal feed**:
**My calendar**, sent to the calendar app a human already uses.
_Avoid_: personal feed

**Feed link**:
The private address of a human's **iCal feed**.
_Avoid_: feed URL, feed token
