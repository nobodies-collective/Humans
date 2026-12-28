<!-- freshness:triggers
  src/Sections/Humans.Events/**
  src/Sections/Humans.Events/Contracts/**
-->
<!-- freshness:flag-on-change
  Submission/moderation workflow, Event state machine, bulk CSV upload rules, public /api/events surface, and email triggers. Review when Event Guide controllers, service, or entities change.
-->

# Event Guide Management

Camp organisers and individuals submit activities through Humans; moderators review them before publication. The rules are in [Events.md](../Events.md), the pages and API in [routing.md](../routing.md). The [in-app browser](27-guide-browser.md) describes the separate member discovery journey.

## User Stories

### US-26.1: Prepare the guide

As an EventsAdmin, I configure the guide edition and submission dates, then maintain categories and shared venues so organisers can submit for the current event.

### US-26.2: Submit camp activities

As a Camp Lead or Workshop Lead, I use my barrio's block on My Submissions to create activities and review their status alongside my personal submissions.

### US-26.3: Submit an individual activity

As an active member, I submit an activity at a shared venue, with an optional host and location note, so it can appear in the guide.

### US-26.4: Review submissions

As a moderator, I review pending submissions and overlap warnings, then approve, reject or request edits. Reasons let the organiser understand what to change; the moderation history records the decision.

### US-26.4b: Withdraw an activity

As a submitter or authorized moderator, I withdraw an activity that should no longer appear in the guide.

### US-26.5: Respond to feedback

As a submitter, I read the rejection or edit-request reason, revise the activity and resubmit it for review without losing its moderation history.

### US-26.6: Browse the published guide

As an attendee using a guide client, I discover approved activities and their recurring occurrences through the published API.

### US-26.7: Exclude unwanted categories

As an attendee, I save excluded categories so personalized guide results omit content I do not want to see.

### US-26.8: Build a personal schedule

As a signed-in attendee, I save activities or recurring occurrences as favourites and review my chronological schedule across devices.

### US-26.10: Manage a barrio programme by CSV

As a Camp Lead or Workshop Lead, I download the barrio's current programme from My Submissions, edit existing rows or add new ones, then upload it. Row feedback lets me correct the file before any changes are saved. Unchanged rows retain their status, and omitted rows remain untouched. The format is [below](#barrio-csv-format).

### US-26.9: Prepare the print guide

As a moderator, I open the printable guide to prepare the programme for the layout team. A managing operator can also download the approved-guide CSV; the printable page is HTML, not a generated PDF.

## Barrio CSV format

The template holds the camp's events that are not withdrawn. The file must be UTF-8, up to 1 MB, with commas or semicolons between columns. Lines that start with `#`, extra columns and the order of the columns do not matter. `Title`, `Description`, `Category`, `Date`, `StartTime`, `DurationMinutes`, `IsRecurring` and `PriorityRank` must be there as columns.

A changed row goes back for review; an unchanged row keeps its status. A withdrawn event cannot be changed.

| Column | Rules |
| --- | --- |
| `Id` | Keep it to change that event. Leave it empty for a new one. Each id may appear once and must belong to this camp. |
| `Barrio`, `Status` | For your information; ignored on upload. |
| `Title` | Required, up to 80 characters. |
| `Description` | Required, up to 450 characters. |
| `Category` | Required. The name of a category in use. |
| `Date` | Required, `yyyy-MM-dd`. |
| `StartTime` | Required, `HH:mm`. |
| `DurationMinutes` | Required, 15 to 480 in steps of 15. |
| `LocationNote` | Up to 120 characters. |
| `Host` | Up to 40 characters. |
| `IsRecurring` | `true` or `false`; empty means `false`. |
| `RecurrenceDays` | Only for a repeating event: `Mon Tue Wed Thu Fri Sat Sun`, with spaces. At least one must fall within the event. |
| `PriorityRank` | 1 to 100, where 1 goes first; empty means unranked. |
