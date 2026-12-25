<!-- freshness:triggers
  src/Sections/Humans.Shifts/Services/VolunteerTrackingService.cs
  src/Sections/Humans.Shifts/Data/ShiftRepository.cs
  src/Sections/Humans.Shifts/Data/VolunteerTrackingRepository.cs
  src/Sections/Humans.Shifts/Controllers/VolunteerTrackingController.cs
  src/Sections/Humans.Shifts/Views/VolunteerTracking/**
  src/Sections/Humans.Shifts/Services/VolunteerTrackingExportService.cs
  src/Sections/Humans.Shifts/Models/VolunteerTrackingXlsxBuilder.cs
  src/Sections/Humans.Shifts/ViewComponents/ProfileShiftsViewComponent.cs
-->
<!-- freshness:flag-on-change
  Build cohorts, cell precedence, coordinator annotations, profile strip or export behavior changed.
-->

# Volunteer Tracking

The restricted `/Shifts/Dashboard/VolunteerTracking` page lets operators find build-schedule gaps and people who declared availability but have not booked build work. It also distinguishes a genuine gap from approved time off or a move to camp set-up.

## User Stories

### US-47.1: A Board member, Admin or Shifts Admin identifies a schedule gap
Scan the build heatmap and gap badges, hide rows without gaps or already marked for camp set-up, and inspect declared-but-unbooked volunteers separately. Open a cell to inspect its commitments and the available operator actions.

### US-47.2: An Admin or Shifts Admin marks the start of camp set-up
Record the day a volunteer joins camp set-up so subsequent days stop appearing as gaps. Move or clear that marker when plans change. Mark or clear an individual day off where the controls permit it, with an optional reason.

## Export and Profile Journeys

A Board member can inspect the heatmap. Board alone cannot change a marker or export it. An Admin or Shifts Admin can export a department, phase, sub-period or custom range. Submitting an incomplete or invalid date range returns a bad request without generating a workbook. Correct the range and try again.

On another human's profile, Admins, Shifts Admins and callers who can manage or approve shifts can see the build strip when data is available. The component omits it on one's own profile. The availability controls use the separate write policy.

## Functional Contract

Who may read, change and download this is in the [access rules](../Shifts.md#actors--roles).

**Camp set-up and days off.**

- The start of camp set-up must be before the gates open, and not before the volunteer's first pending or confirmed build shift. A note of at most 500 characters can go with it.
- Setting or moving that start removes the days off on or after it. Each removal is audited.
- A day off can only be a build day on which the volunteer has no pending or confirmed build shift. Its reason is cut off at 200 characters. Marking the day again replaces the reason.
- An Admin or Shifts Admin can add available days for a volunteer only within the build. Volunteers themselves can choose any day from the first build day to the last strike day.

**Who is listed.** The page covers the build days of the active event and counts pending or confirmed signups on Build and All rotas.

- The main list has everyone with such a signup, except humans who declared they are not attending.
- The unbooked list has humans with a ticket, or recorded as attended, who declared build availability and have no such signup.

**What a day shows.** The first match wins.

- Main list: camp set-up, outside the expected days, confirmed, pending, day off, gap. The expected days run from the first signup to camp set-up or gate opening. Future gaps count too.
- Unbooked list: camp set-up, then available. An available day counts as unbooked only once it has passed.
- Profile strip: camp set-up, signup, day off, gap, available. It shows one human whether or not either list includes them.

**Export.**

- A row is a human with confirmed work in the range. They appear under the team they worked the most hours for in that range, and each day takes the colour of that day's main team.
- The day before their first shift in the range counts as arrival. The on-site total counts arrival and working days.
- Hours are split at midnight event time and use real elapsed time, so clock changes do not distort them.
- A department filter covers that team's own rotas, not its sub-teams'.
- A phase overrides any dates sent with it. With no phase and no dates, the export covers the whole event.

## Related Features

- [Shift Management](shift-management.md)
- [Shift Signup Visibility](shift-signup-visibility.md) — browse visibility does not grant tracking access
- [Event Participation](../../../Humans.Tickets/Docs/features/event-participation.md)
