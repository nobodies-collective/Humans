<!-- freshness:triggers
  src/Sections/Humans.Calendar/Controllers/**
  src/Sections/Humans.Calendar/Services/**
  src/Sections/Humans.Calendar/Domain/**
  src/Sections/Humans.Calendar/Data/Configurations/**
  src/Sections/Humans.Calendar/Views/**
  src/Sections/Humans.Calendar/Models/**
  src/Sections/Humans.Calendar/Contracts/**
-->
<!-- freshness:flag-on-change
  Calendar event/recurrence rules, soft-delete, audit-log triggers, and the open-edit model — review when Calendar service/entities/controller change.
-->

# Calendar

## What this section is for

The Calendar is a shared community calendar for all of the org's teams. It shows one-off events and repeating ones — team meetings, regular workshops, planning sessions, whatever a team wants to put on the radar.

Anyone signed in can browse the calendar, add events to any team, and edit or cancel existing ones. Every change is written to the audit log, so there's always a clear record of who did what. The calendar is deliberately open — keeping a record is the safeguard, not locking people out.

## Key pages at a glance

- **Month view** (`/Calendar`) — the main calendar grid for the current month
- **List view** (`/Calendar/List`) — the same month as a simple list
- **Upcoming** (`/Calendar/Agenda`) — what's coming up, from today onwards (the next 60 days by default)
- **One team's calendar** (`/Calendar/Team/{teamId}`) — one team's month, day by day, as a list
- **Event detail** (`/Calendar/Event/{id}`) — full details, including the next few times a repeating event happens
- **Add an event** (`/Calendar/Event/Create`) — the new-event form
- **Edit an event** (`/Calendar/Event/{id}/Edit`) — change an event, with all its dates if it repeats

## As a Volunteer

Anyone signed in can do everything on the calendar — view, add, edit, cancel, and manage repeating events. There are no role restrictions. Every change is recorded in the audit log.

### Browse what's on

Use the month grid at `/Calendar`, the list at `/Calendar/List`, or what comes next at `/Calendar/Agenda`. To see one team's calendar, open it from the team's page or from the team name at the top of any of its events' pages. Open any event for the full details. Times are shown in the timezone picked at the top of the page; change it there and the page reloads in the new zone.

The calendar of all teams also shows public items from other parts of the system, labelled with where they came from; their links take you back there rather than to a calendar event.

![A month in the calendar, with one-off events, repeating meetings and a two-day workshop](img/calendar-month.png)

### Add an event

Go to `/Calendar/Event/Create`. Every event needs a title and a team it belongs to — the team list covers every active, non-hidden team. Tick **All-day event** and you pick a start date and an end date (the end date is included, so a one-day event uses the same date twice); leave it unticked and you pick a start time and an end time instead. You can also add a description, a location, and a meeting URL. For repeating events, set how often it repeats and the timezone (the default is the zone picked at the top of the calendar pages).

### Edit or cancel

Open an event and use edit or delete. Editing a repeating event changes all its dates, except what you changed on one date. If you only want to change **one** date — a different time or place that week — use **Change this date only** next to it under **Upcoming dates**. To drop one date without affecting the rest, use **Cancel this date**. Deleted events disappear from the calendar but stay in the audit record.

Every event page ends with a change-history panel listing who created, edited, or cancelled what, so you can see the record without leaving the event.

### Subscribe in your own calendar app

Below the month grid at `/Calendar` is your iCal feed card. The first time, press **Create my feed link** to get your link. Copy it into any calendar app that subscribes to iCal feeds and it shows your shift signups, your favourites from the event guide, your working groups' meetings and announced General Assemblies — not the community calendar's events. The link is private: anyone who has it can read the feed. **Replace feed link** gives you a new one, and every copy you handed out before stops working.

## Related sections

- [Teams](Teams.md) — every calendar event belongs to a team.
- [Admin](Admin.md) — calendar changes show up in the audit log.
