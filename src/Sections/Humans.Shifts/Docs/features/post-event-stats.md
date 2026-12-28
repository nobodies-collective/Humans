<!-- freshness:triggers
  src/Sections/Humans.Shifts/Services/ShiftManagementService.cs
  src/Sections/Humans.Shifts/Models/PostEventStats.cs
  src/Sections/Humans.Shifts/Controllers/ShiftDashboardController.cs
  src/Sections/Humans.Shifts/Views/ShiftDashboard/PostEventStats.cshtml
-->
<!-- freshness:flag-on-change
  Outcome counts, completion rates, department rollup or report access changed.
-->

# Post-Event Stats Dashboard

The active-event report at `/Shifts/Dashboard/PostEventStats` helps the Board and shift operators debrief recorded participation. It covers the stats-dashboard portion of nobodies-collective/Humans#161; the requested CSV export remains deferred pending a GDPR decision.

## User Stories

### US-PES.1: Admin Sees Event-Level Completion and No-Show Rates
Inspect shift, confirmed-signup and no-show totals and the completion rate. Distinguish an event with no recorded outcomes from one with measured completion.

### US-PES.2: Admin Sees Per-Department Breakdown
Compare department completion and Build/Event/Strike badges, then follow a department link to its shift-management page when one is available.

### US-PES.3: Dashboard Access Is Gated
Restrict this report to Admin, Board and ShiftsAdmin. Regular volunteers and department coordinators cannot open it solely through ordinary browse or departmental management access.

## Functional Contract

- The report counts every shift in the active event except admin-only shifts and those on hidden rotas, even shifts nobody signed up for.
- The no-show rate is no-shows divided by confirmed plus no-show signups, rounded to the nearest whole percent, halves up. Completion is 100 minus that. Other signup states do not count.
- With no confirmed or no-show signups, the page shows a dash instead of a rate.
- A shift's own day decides its phase, not its rota's period.
- A sub-team's shifts, promoted or not, count under its parent department.

[Authorization](../authorization.md) says who may open it.

## Related Features

- [Shift Management](shift-management.md)
- [Workload Dashboard](workload-dashboard.md)
