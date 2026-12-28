<!-- freshness:triggers
  src/Sections/Humans.Calendar/**
-->
<!-- freshness:flag-on-change
  Community Calendar use cases: discover team events, focus on one team, create or correct events, and change individual occurrences. Functional rules live in Calendar.md.
-->

# Community Calendar use cases

Teams need a shared place to publish meetings, workshops and gatherings so humans can discover what is happening across the organization.

The rules, and the personal feed, are in [Calendar.md](../Calendar.md).

## US-39.1 — Browse the community calendar

As a signed-in human, I want to browse upcoming events and open their details so I can find activities across teams.

Pages use the time zone my browser reports, or the organization's when it reports none. Each page names the zone and lets me pick another for my session.

## US-39.2 — Focus on a team

As a signed-in human, I want to view one team's calendar so I can focus on the team I care about.

## US-39.3 — Create a team event

As a signed-in human, I want to publish a single or recurring team event so the community can discover a meeting or workshop.

I choose how often it repeats, on which days, and whether it ends never, on a date or after a number of times. A custom repeat rule can be up to 500 characters and stays exactly as written; editing never rewrites a rule the picker cannot show.

## US-39.4 — Correct or remove an event

As a signed-in human, I want to correct a team's event or remove it when it is no longer happening, even if I did not create it.

The form shows a repeating timed event in the series' own time zone, and a one-off event in mine.

## US-39.5 — Change one occurrence

As a signed-in human, I want to cancel or reschedule one occurrence so I can handle a changed meeting without replacing the recurring series.

Reopening a changed occurrence shows what was changed before. Clearing a field returns it to the series.
