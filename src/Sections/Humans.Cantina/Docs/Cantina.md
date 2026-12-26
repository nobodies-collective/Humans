<!-- freshness:triggers
  src/Sections/Humans.Cantina/**
  tests/Humans.Cantina.Tests/**
-->
<!-- freshness:flag-on-change
  Cantina access gate, weekly-roster aggregation, on-site definition, the dietary-profile store, and the MedicalConditions exclusion — review when Cantina services/controllers/views change, or when Shifts changes the shape of `shift_volunteer_event_profiles` / `shift_signups`.
-->

# Cantina

## Purpose

Cantina tells the kitchen how many people it is feeding, and what they can and cannot eat. Members say once what they eat; the food team sees who is on site each day and plans from that.

**What good looks like.** The kitchen opens one week and knows how much to buy, or one day and knows whose plate needs care. A member with an allergy is counted correctly without having to explain it again at every meal.

**Deliberate choices.** Answering is a choice: a member can decline, and the reminders stop. Not answering never keeps anyone from signing up for a shift. Allergies and intolerances with names on them are hidden until someone asks to see them, and each look is recorded. Who is on site comes from confirmed shifts, so nobody has to register for meals.

**Out of scope.** Medical conditions, which a member records separately in their profile and the kitchen never sees; menus, stock and purchasing; and feeding people who have no shift.

## Invariants

"Cantina admin" means a human with the Cantina Admin or Admin role.

### Access and privacy

- **Cantina-1.** Only Cantina Admin, Admin and Board can open the food roster.
- **Cantina-15.** Only Cantina Admin and Admin can download the food roster.
- **Cantina-2.** Members see and change only their own food answers.
- **Cantina-3.** The food roster opens with weekly numbers only, and that includes allergies and intolerances.
- **Cantina-14.** A viewer has to press a button to see who has which allergy or intolerance, the daily counts, and answers typed under Other (Cantina-4).
- **Cantina-4.** Asking to see the hidden food answers shows them only for the chosen week or day, and only once.
- **Cantina-16.** Each time someone asks to see hidden food answers, the audit log records who looked, at which week or day, and at how many people.
- **Cantina-5.** The audit entry for a roster download contains nobody’s food answers.
- **Cantina-6.** Cantina never shows or stores medical conditions.

### Food answers

- **Cantina-7.** A member can decline to give food answers, which deletes their earlier answers and stops the reminders.
- **Cantina-17.** A member who declined to give food answers can still answer later, which undoes the decline.
- **Cantina-8.** Missing food answers never block a shift signup.
- **Cantina-9.** Choosing "Other" for an allergy or intolerance requires saying what it is.

### Who is counted

- **Cantina-10.** The food roster counts a person on the days they have confirmed shifts and on the day before their first confirmed shift of the event.
- **Cantina-11.** Only confirmed signups count; pending, refused, cancelled, bailed and no-show signups do not.
- **Cantina-12.** A week counts each human once, however many days they are there.
- **Cantina-13.** Humans who declined or have not answered are still counted as people to feed, and shown as unanswered.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in human | Save, change or decline their own food answers, even before their membership is active |
| Cantina Admin, Admin | Read the weekly and daily roster, reveal the hidden answers, download both as CSV |
| Board | Read the roster and reveal the hidden answers |

## Negative Access Rules

- Members and coordinators of the kitchen team **cannot** open the food roster unless they are Cantina Admin, Admin or Board.
- Board **cannot** download the roster.
- Nobody **can** change another member's food answers.

## Concepts

- **Roster**: the humans on site in one week or on one day, with what they eat.
- **Food answers**: a meal preference, allergies and intolerances. A member with a preference has answered.
- **Arrival day**: the day before someone's first confirmed shift.

## Triggers

- **A member who has neither given nor declined food answers** gets an item in their things to do.
- **A member who has neither given nor declined food answers** also gets a reminder on the shift pages while they have an upcoming full-day shift or one of at least six hours.
- **Revealing answers** and **downloading a roster** each write one audit entry, never one per member shown.
- **A data export** contains the member's food answers.
- **Erasing a member** deletes their food answers.
- **Merging accounts** keeps the surviving account's answers; if it has none, the other account's answers move over, a decline included.

## Architecture

**Owning services:** `CantinaRosterService` (the roster), `DietaryProfileService` (members' answers)
**Owned tables:** `cantina_dietary_profiles`
**Caching:** none.

| Public interface | For |
|---|---|
| `ICantinaService` | Food answers, read by Users for its reminder |

What the code does on purpose, and a change could easily break:

- **The CSV contains names and allergies in the clear.** That is why it needs a stronger role than the page and is audited every time, even when empty.
- **The audit entry is about the roster, not each person on it.** One entry per member would itself record who has allergies.
- **The arrival day looks at the whole event**, not the week on screen, or somebody whose first shift is on Monday would go unfed on Sunday.
- **A decline is stored as an answer of its own.** Reading an empty row as "not answered" would restart the reminders.
- **Days are the event's days**, in its own timezone.

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [the roster](features/daily-roster.md), [dietary information](features/dietary-nudge.md)
