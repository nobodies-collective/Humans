<!-- freshness:triggers
  src/Sections/Humans.Cantina/**
-->
<!-- freshness:flag-on-change
  Cantina roster use cases: weekly shopping, week navigation, offline export, privacy and daily meal preparation. Functional rules live in Cantina.md.
-->

# Cantina roster use cases

The kitchen plans shopping and batch preparation across a week, then needs a person-by-person view when preparing a particular day's food. These are different views of the same on-site cohort.

[Cantina.md](../Cantina.md) owns who counts as on site, who may see and download what, and the audit. [Dietary information use cases](dietary-nudge.md) describe how humans supply the answers.

## US-36.1 — Plan the week's meals

As an authorized roster viewer, I want the week's unique head count and dietary aggregates, with daily summary counts, so I can plan shopping and preparation without counting the same human repeatedly.

## US-36.2 — Plan another week

As an authorized roster viewer, I want to navigate between weeks so I can plan build, event and strike periods.

## US-36.3 — Work offline

As a Cantina Admin or Admin, I want weekly and daily CSV downloads so I can plan and prepare food without relying on a live browser session.

The weekly file `cantina-roster-week-of-<date>.csv` has one row per human: Name, ArrivesOn, NoShift, Dietary, DietaryOther, Allergies, AllergyOther, Intolerances, IntoleranceOther. `NoShift` lists the days of that week on which the human has no confirmed shift, leaving out their arrival day. The daily file `cantina-day-<date>-matrix.csv` has a column per diet, allergy and intolerance.

## US-36.4 — Protect dietary information

As a human supplying dietary answers, I want access limited to authorized readers and sensitive details disclosed through the audited path so guessing a roster URL does not reveal them.

## US-36.5 — Prepare one day's food

As an authorized roster viewer, I want to see the humans on site for one day and their dietary requirements so I can prepare the right portions for that day.
