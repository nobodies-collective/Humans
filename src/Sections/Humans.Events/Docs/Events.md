<!-- freshness:triggers
  src/Sections/Humans.Events/**
  src/Sections/Humans.Events/Contracts/**
  src/Sections/Humans.Camps.Contracts/**
  src/Sections/Humans.Users.Contracts/**
  src/Sections/Humans.Settings/Contracts/ISettingsService.cs
  src/Sections/Humans.Settings/Contracts/IEventSettingsChangeListener.cs
  src/Sections/Humans.Camps/Contracts/HumansCampControllerBase.cs
  tests/Humans.Events.Tests/**
-->
<!-- freshness:flag-on-change
  Event submission/moderation lifecycle, guide settings window, public API surface, favourites/preferences, and the IEventService public contract — review when Events services/entities/controllers/view component change.
-->

# Events

## Purpose

This section makes the event guide: the programme of workshops, performances, talks and parties at the event. Camps and individual members propose what they want to put on, moderators check it, and everyone can browse the result, save favourites and see their own schedule.

**What good looks like.** Someone with an idea sends it in within a few minutes and hears by email whether it is in. Moderators see at once what waits for them and which events of one camp overlap. Members find something worth going to and have it in their own calendar. The printed guide comes from the same list.

**Deliberate choices.** Nothing is published before a moderator approves it. Once approved, a submitter cannot quietly change an event; a moderator can fix a mistake without taking it out of the guide. New events come in only during a set window; reworking an event that is not approved yet, and withdrawing one, stay possible after it.

**Out of scope.** The event's own dates (Settings), who leads a camp (Camps), volunteer shifts (Shifts), and the team calendar and the personal calendar feed itself (Calendar).

## Invariants

### Sending in an event

- **Events-1.** New events are accepted only while the submission window is open: from its opening moment until its closing moment.
- **Events-2.** Editing, resubmitting and withdrawing stay possible after the window closes, except by CSV upload, which works only while it is open.
- **Events-3.** An event sent in by a member for themselves needs a shared venue that is in use. A camp's event takes place at the camp and has none.
- **Events-4.** An event needs a category that is in use when it is sent in or resubmitted.
- **Events-5.** An event that repeats can repeat only on days of the event it belongs to.
- **Events-6.** A CSV upload is accepted whole or not at all. Events missing from the file stay as they are.

### Review

- **Events-7.** Only approved events appear in the guide, the search, the public API, the exports and the print guide. In the search, Events Admin and Admin also find the events that were sent in but not approved, marked with their status.
- **Events-8.** Only a pending event can be approved, rejected or sent back, and rejecting or sending back needs a reason.
- **Events-9.** A submitter can change an event that is pending, rejected or sent back, not an approved one. The one exception: a camp's CSV upload can change an approved event, which then leaves the guide until it is approved again.
- **Events-10.** A moderator can correct any event without changing its status, its camp or its submitter.
- **Events-11.** A submitter or a moderator can withdraw a pending or approved event. Withdrawal is final.
- **Events-12.** Every moderator decision, correction and withdrawal is kept with who did it, and is never changed or deleted.

### The guide

- **Events-13.** The guide shows one event at a time. Entries for other events are kept, and still reach their submitter's data export.
- **Events-14.** Only an approved event can be saved as a favourite, whole or for one of its days, and only once.
- **Events-15.** A member's excluded categories are left out of what they browse and of their own results in the API.
- **Events-16.** The public API needs no sign-in, and shows the host's name, or the submitter's burner name for an individual event.
- **Events-17.** A category or venue that events use cannot be deleted, only taken out of use.

### Opening and closing

- **Events-18.** While Events is closed, its pages, menu, search results and API are gone. The settings stay, so that it can be opened again.
- **Events-19.** Events without dates is open.
- **Events-20.** Forcing Events or the submission window open or closed beats the dates until an Events Admin or Admin goes back to them.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone, signed in or not | Read the approved events, camps and categories through the public API |
| Any active member | Additionally: browse the guide; send in, edit and withdraw their own events; save favourites; exclude categories |
| Camp Lead, Workshop Lead | Additionally: send in, edit and withdraw their camp's events, one by one or by CSV |
| Camps Admin | The same for every camp's events |
| Board | View the moderation queue, dashboard, categories, venues, export page and print guide |
| Events Admin, Admin | Everything Board can see. Additionally: approve, reject, send back, correct and withdraw events; manage the guide settings, categories and venues; open and close Events; download the guide as CSV |

## Negative Access Rules

- Members **cannot** approve, reject, send back or correct another person's event.
- Members **cannot** send in an event for a camp unless they are its Camp Lead or Workshop Lead.
- Workshop Leads **cannot** manage anything else about the camp.
- Events Admins **cannot** send in or upload events for a camp unless they also lead it.
- Board **cannot** decide on an event, change the guide or download the CSV.
- Camps Admin **cannot** open the moderation queue.
- Other websites **cannot** read or change a member's favourites or excluded categories.

## Concepts

- **Event guide**: the approved programme for one event. The word "event" also names an entry in it.
- **Barrio event**: an entry sent in for a camp. An **individual event** is sent in by a member for themselves.
- **Status**: Pending, Approved, Rejected, sent back for edits, or Withdrawn. Draft exists, but nothing is sent in as a draft.
- **Host**: the name shown for whoever runs the event.
- **Shared venue**: a place on the site that belongs to no camp.
- **Priority**: a camp's own ranking of its events. It decides which ones fit in the print guide.
- **Moderator**: an Events Admin or Admin.

## Triggers

- **Sending in an event, approving it, rejecting it or sending it back** emails the submitter. A CSV upload, an edit, a withdrawal and a moderator's correction email nobody.
- **Saving a favourite** puts the event in the member's schedule and personal calendar feed.
- **Changing when Events or the submission window is open** writes an audit entry with who did it.
- **Downloading the guide as CSV** writes an audit entry with who did it and how many rows it held.
- **Merging accounts** moves events and favourites to the surviving account. Its own excluded categories win.
- **A data export** includes every event a member sent in, whatever its status, with the reason each time it was rejected or sent back, their favourites and their excluded categories, without moderators' internal notes.
- **Erasure** deletes the member's favourites and excluded categories and clears the host name on their events. The events stay as a record of the programme.

## Architecture

**Owning services:** `EventService` (events, moderation, favourites, preferences, guide settings), `EventsCaller` (who is a moderator)
**Owned tables:** `events`, `event_guide_settings`, `event_section_settings`, `event_categories`, `event_venues`, `event_moderation_actions`, `event_favourites`, `event_preferences`
**Caching:** `CachingEventService` keeps approved events, categories, venues, guide settings and the section's own window in memory. Moderation and the dashboard always read the database.

| Public interface | For |
|---|---|
| `IEventService` | Approved events (Scanner) |
| `EventsPolicies`, `EventsRoles` | The moderator and reader checks |

What the code does on purpose, and a change could easily break:

- **An old `Features:Events` setting of `false` keeps Events closed** until its window is saved for the first time, so an upgrade does not open it.
- **An existing entry uses its own event's dates and timezone**, not those of the event the guide shows.
- **All day is stored as midnight plus 1,440 minutes.** A camp's event can last at most 480.
- **A favourite without a day means every day of the event.** The unique index counts two empty days as the same.
- **When an event cannot be spread over its days** (no days chosen, or no gate date), it falls back to the time it was written with, and a favourite for one day counts for the whole.
- **A CSV row whose weekdays did not change keeps its stored days**, because turning weekdays back into days would add repeats.
- **`api/events` returns only the first start time** for a single event or one camp; the full list has every repeat.
- **The guide's publish date is stored but does nothing.** Approved events show at once.

## Reference

- [Routes](routing.md): pages, actions and API
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [managing the guide, and the CSV format](features/Events-feature.md), [browsing the guide](features/27-guide-browser.md)
