<!-- freshness:triggers
  src/Sections/Humans.Calendar/**
-->
<!-- freshness:flag-on-change
  Calendar use cases: discover team events, focus on one team, create or correct events, and change individual dates. Functional rules live in Calendar.md.
-->

# Calendar use cases

Humans need one place that shows what concerns them: what is for everyone, and what their teams, workgroups, shifts and favourites bring.

The rules, and the iCal feed, are in [Calendar.md](../Calendar.md).

## US-39.1 — Browse my calendar

As a signed-in human, I want to see what is coming up for me and open its details so I know where to be.

Checkboxes hide public events, teams, workgroups or personal items on the page. All are ticked on each visit.

Pages use the time zone my browser reports, or the organization's when it reports none. Each page names the zone and lets me pick another for my session.

## US-39.2 — Focus on a team

As a signed-in human, I want to view one team's calendar so I can focus on the team I care about, and favourite an event of a team I'm not on so it lands on my calendar.

## US-39.3 — Create a team event

As a signed-in human, I want to publish a one-off or repeating team event so my team has it on their calendars. As the team's coordinator or on the Board, I can make it public so everyone does.

I choose how often it repeats, on which days, and whether it ends on a date or after a number of times, within six months. Past three months and a week the form says so.

## US-39.4 — Correct or remove an event

As a signed-in human, I want to correct a team's event or remove it when it is no longer happening, even if I did not create it.

The form shows a repeating timed event in the event's own time zone, and a one-off event in mine.

## US-39.5 — Change one date

As a signed-in human, I want to cancel or change one date so I can handle a changed meeting without replacing the repeating event.

Reopening a changed date shows what was changed before. Clearing a field returns it to the event's own value.
