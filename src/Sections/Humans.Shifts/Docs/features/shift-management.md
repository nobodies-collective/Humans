<!-- freshness:triggers
  src/Sections/Humans.Shifts/Services/**
  src/Sections/Humans.Shifts/Controllers/ShiftsController.cs
  src/Sections/Humans.Shifts/Controllers/ShiftAdminController.cs
  src/Sections/Humans.Shifts/Controllers/ShiftCopyAdminController.cs
  src/Sections/Humans.Shifts/Views/ShiftCopyAdmin/**
  src/Sections/Humans.Shifts/Controllers/ShiftDashboardController.cs
  src/Sections/Humans.Shifts/Models/ShiftDashboardPageBuilder.cs
  src/Sections/Humans.Shifts/Views/ShiftDashboard/**
  src/Sections/Humans.Shifts/ViewComponents/DashboardShiftsViewComponent.cs
  src/Sections/Humans.Shifts/Views/Shared/Components/DashboardShifts/**
  src/Sections/Humans.Shifts/Domain/**
  src/Sections/Humans.Shifts/Contracts/ShiftsRoles.cs
-->
<!-- freshness:flag-on-change
  Shift setup, signup journeys, dashboard presentation or coordinator capabilities changed.
-->

# Shift Management

Shifts lets coordinators staff multi-day events and volunteers find work across Set-up, Event and Strike. The section owns rotas and signups; Settings owns the event calendar.

## User Stories

### US-25.1: Admin Configures Event
Configure the event calendar at `/Settings#event` and Shifts' browsing switch and build sub-periods at `/Settings#shifts`.

**Copy an earlier plan.** An Admin opens `/Shifts/Admin/Copy` and chooses an earlier source for the active event. The most recent event may be first in the list. The Admin must still select one. An invalid source or missing target leaves the plan untouched.

If one department already has a rota and another is starting from scratch, the first keeps its work. The second gets hidden rotas and eligible shifts, without signups. Check the report for skipped teams and out-of-period shifts. Inactive and system teams do not take part. Department managers check the dates and staffing before publishing. A failed notice leaves the copy in place. Check the saved plan before retrying.

### US-25.2: Coordinator Manages Rotas and Shifts
Create departmental rotas, choose their signup policy, priority and visibility, and enter individual or bulk shifts. Stage a hidden rota before opening it to volunteers, move it to another department, or remove it when deletion is allowed. Saved rota and shift changes, including deletion and bulk generation, leave service-owned audit entries whether made in web forms or MCP. Previews and generation that adds no shifts leave none.

### US-25.3: Volunteer Browses and Signs Up
Find work by department, phase, dates or tags, inspect staffing and participants, and toggle individual days without reloading the page. Use the onboarding shift step for a date-range signup. Receive conflict, capacity or access feedback without losing the displayed row.

### US-25.4: Coordinator Approves/Refuses Signups
Review a pending request and approve or refuse it. A coordinator can also assign a human directly or remove a confirmed assignment. For a range approval, read the outcome by day. Overlap warnings arrive **after the decision is saved**.

For example, Monday conflicts with another confirmed shift but has a free place. Tuesday has filled up. Approval confirms Monday with an overlap warning and refuses Tuesday. Check the saved dates and coordinate with the human about the clash. If every day has filled up, approval reports failure and all those requests are already refused. A notice failure leaves those decisions in place.

### US-25.5: Volunteer Manages Their Shifts
Review upcoming, pending and past commitments on `/Shifts/Mine` and bail from an individual signup or a shared range when allowed. The reusable signup card also shows commitments on the dashboard and authorized human-detail view.

A human trying to leave a Set-up shift after the early-entry deadline can be refused. Check that the commitment is still shown and contact a shift administrator. This restriction is separate from the capacity warning on a pending request.

### US-25.7: Guided Shift Discovery
A Volunteer with no upcoming confirmed or pending signups sees an introduction to the three phases and urgent work when browsing is open. Existing participants see their signup card and recommendations instead; off-season Volunteers see the season-wrapped note.

### US-25.8: Rota Tags and Volunteer Preferences
Coordinators label rotas with shared tags, reusing existing labels or creating one from the department page. Volunteers filter by tags, save preferred tags directly from browse, and recognize matching rotas by their star.

### US-25.6: Post-Event No-Show Tracking
After a shift ends, a coordinator records a confirmed participant's no-show so the participation history reflects what happened.

## Coordinator Dashboard

Use `/Shifts/Dashboard` to compare staffing across departments and phases, inspect pending work and coordinator activity, and view signup/login trends. Expected on site by day counts the humans who marked each day as available or have a confirmed shift starting that day, each once and across all departments, without those who said they are not coming. The period filter applies to it; the department and date filters do not. Drill into a department or rota to find understaffed work. Additional reporting journeys are documented in [Volunteer Tracking](47-volunteer-tracking.md), [Post-Event Stats](post-event-stats.md) and [Workload Dashboard](workload-dashboard.md).

## Functional Contract

[Shifts invariants](../Shifts.md#invariants) owns the access, visibility, capacity, overlap and early-entry rules. The same document owns the [access rules](../Shifts.md#negative-access-rules); the pages are listed under [routes](../routing.md). The details below belong to this spec.

### Signup states

| From | Can become |
|---|---|
| Pending | Confirmed (approved), Refused, Bailed, or Cancelled by the system |
| Confirmed | Bailed, NoShow, or Cancelled (removed by a coordinator, or by the system) |

The other states are final. The system cancels signups when an account is deleted. A reason given with a refusal, bail or removal is at most 1000 characters; a longer one is refused and nothing changes.

### Days in each period

Day 0 is gate opening. Both ends are included.

| Rota period | Days a shift may fall on |
|---|---|
| Build | First build day to day -1 |
| Event | Day 0 to the last event day |
| Strike | The day after the event ends to the last strike day |
| All | First build day to the last strike day |

### Bulk generation

- On Build, Strike and All rotas the staffing grid creates all-day shifts and skips days that already have one. If a day appears twice, the last entry wins.
- On Event rotas the generator creates every time slot on every chosen day. It does not skip days that already have shifts.

### Copying an earlier event

- A copied rota keeps its name, text, priority, policy, period and tags. A copied shift keeps its day, times, staffing, admin-only flag and description.
- A shift whose day falls outside its rota's period in the active event is left out and reported.
- If Shifts has no settings for the active event yet, the source's build sub-periods are copied. Whether browsing is open is never copied.
- The copy is refused when there is no active event, the source is unknown, or the source does not open before the active event.

### Tags

- Creating a tag whose name already exists, ignoring case, reuses the existing tag.

### Urgency

Urgency = open places × priority weight × shift hours × 2 if below the minimum × closeness.

- Priority weights are 1 for Normal, 3 for Important and 6 for Essential.
- Closeness is 1 + 10 / (1 + days until the shift starts), never counting fewer than zero days.
- A full shift scores zero.
- A short list of recommendations keeps a place for the best Event shift and the best Strike shift, then fills up by score.

### Dashboard figures

- The overview, department tables, coverage heatmap and shift-length breakdown leave out hidden rotas and admin-only shifts. The urgent-shift list, daily staffing and staffing-hours charts, coordinator activity and signup trends include them.
- A pending request is stale after three days.
- Coordinator activity lists teams with pending requests on their own or their sub-teams' shifts.
- The login trend knows only each human's latest login, so earlier days are undercounted.
- Daily staffing hours count only the part of a shift that falls within that day, in event time, times its maximum number of humans. A shift that ends exactly at midnight does not count on the next day.
- A chosen phase overrides any dates sent with it. A single date leaves the other end open, and dates in the wrong order are swapped. A sub-period applies only to Build.
- Board and Admins also see new signups per day on the Community dashboard: every signup made for the active event, whatever became of it, over the last 28 full UTC days.
- The department filter follows the [coverage pies](department-coverage-pies.md#functional-contract).

## Planning with an agent (MCP)

A connected agent has two tools. They follow the same rules, and leave the same audit entries, as the web pages.

- `shifts` reads. It gives the active event's dates and rotas and what they still need, for everything the caller can browse or for one team; with a rota or shift, the staffing in event time. `managed=true` lists the teams whose shifts the caller manages, also those with no rotas yet.
- What is still needed is added up per shift, so extra people on one shift never hide a shortage on another.
- Hidden and empty rotas, admin-only shifts and practical information of a team show to whoever may open that team's shift page. Somebody holding the shifts permission elsewhere sees hidden and admin-only work too, but not the practical information. The tool never says who signed up.
- `shift_manage` adds or changes one rota or shift at a time, and only for a team where the caller holds the shifts permission. New rotas start hidden; `hidden=false` publishes them. What is left out stays as it is; an empty text clears it.
- `preview` and `generate` do the same checks for one shift a day from `date` through `end`. A preview saves nothing and is not audited. The [bulk generation](#bulk-generation) rules apply.
- The tools cannot sign up, assign or review anyone, move a rota, or delete anything.

## Related Features

- [Day Filter](day-filter.md)
- [Department Coverage Pies](department-coverage-pies.md)
- [Shift Signup Visibility](shift-signup-visibility.md)
- [Shift Preference Wizard](shift-preference-wizard.md)
- [Email a Rota](email-a-rota.md)
- [Coordinator Roles](coordinator-roles.md)
