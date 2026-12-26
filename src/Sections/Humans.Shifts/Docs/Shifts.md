<!-- freshness:triggers
  src/Sections/Humans.Shifts/**
  src/Humans.Base/Authorization/PolicyNames.cs
  src/Sections/Humans.Tickets.Contracts/ParticipationStatus.cs
  src/Sections/Humans.Teams.Contracts/ITeamService.cs
  src/Humans.Base/Users/IUserMerge.cs
-->
<!-- freshness:flag-on-change
  Shift signup state machine, capacity ceilings, range-block atomicity, voluntelling rules, and coordinator/manager scope — review when Shifts services/entities/controllers change.
-->

# Shifts

## Purpose

Shifts gets the work of the event done. Teams say what they need, on which day and with how many people; members find work that suits them and sign up. It covers building the site, the event itself and taking everything down.

**What good looks like.** A member finds a shift they like in a few minutes, and knows when they are expected and with whom. A coordinator sees early where people are missing, while there is still time to ask. Nobody works two places at once.

**Deliberate choices.** The team that needs the help runs its own rotas. A coordinator may put someone on a shift directly, because that is how work gets filled on site; it is always recorded who did it. Coverage counts per shift, so a crowded shift never hides an empty one. When early entry closes, plans for building the site stay as they are, because entry and food are planned around them.

**Out of scope.** The event's dates, which belong to Settings; who may enter early (Early Entry); what people eat (Cantina); and medical information (Users).

## Invariants

"The shifts permission" below is `Shifts.Manage`, described under [Actors & Roles](#actors--roles). Shifts Admins and Admins hold it on every team. "Assigned" means signed up by somebody else (see [Concepts](#concepts)).

### Access and privacy

- **Shifts-1.** Only someone holding the shifts permission on a rota's team can change that rota and its shifts, review or remove its signups, assign humans to it, or email its volunteers.
- **Shifts-2.** Only the human who signed up, or someone holding the shifts permission on the rota's team, can bail a signup.
- **Shifts-3.** Only a Shifts Admin or Admin can move a rota to another team.
- **Shifts-38.** A rota can be moved only to a top-level department that is not a system team.
- **Shifts-4.** A rota can only be created on a team that is not a system team, for an event that exists in Settings.
- **Shifts-5.** While shift browsing is closed, `/Shifts` opens only for humans who already have a signup in the active event and for anyone holding the shifts permission on some team.
- **Shifts-6.** While shift browsing is closed, humans can sign themselves up only on rotas of a team where they hold the shifts permission; an existing signup does not help.
- **Shifts-7.** Volunteers never see hidden rotas or admin-only shifts while browsing, among recommendations or in department coverage.
- **Shifts-39.** A volunteer who asks directly for an admin-only shift or a shift on a hidden rota is refused.
- **Shifts-8.** Everyone who can browse shifts sees who is signed up for a shift, confirmed or pending.
- **Shifts-9.** The Shifts section holds no health data, because medical conditions belong to Users and answers about food belong to Cantina.

### Signing up

- **Shifts-10.** No signup, assignment or approval takes a shift past its maximum number of confirmed humans.
- **Shifts-11.** The rota's policy alone decides whether a volunteer's signup is confirmed at once or waits for approval; missing consents never hold it back.
- **Shifts-12.** An assigned human is confirmed at once, whatever the rota's policy.
- **Shifts-40.** Someone who signs up on a team where they hold the shifts permission is confirmed at once, whatever the rota's policy.
- **Shifts-13.** Nobody can be signed up or assigned to a shift where they already have a pending or confirmed signup.
- **Shifts-14.** A signup or assignment that overlaps the human's confirmed shifts is refused; a pending request for another shift does not block it.
- **Shifts-15.** Approving a request that overlaps a confirmed shift is allowed, and warns the approver.
- **Shifts-16.** A volunteer's signup for a date range is refused whole if any day clashes with another shift, or if they are already signed up for that day.
- **Shifts-41.** When a coordinator assigns a date range, days that clash with another shift or that the human already has are skipped and reported.
- **Shifts-17.** Full days in a date range are skipped and reported.
- **Shifts-42.** A date range is refused when no day in it has room.
- **Shifts-18.** Bailing or refusing a range covers every day of it that is still open.
- **Shifts-43.** One day of a range can also be bailed or refused on its own.
- **Shifts-19.** Approving a request for a shift that has since filled refuses that request; in a range, the days with room are still confirmed.
- **Shifts-20.** Once early entry closes, only people with the team's shifts permission can sign up for or bail from shifts before gate opening.
- **Shifts-44.** If closed early entry blocks one day of a range, it blocks the whole range.
- **Shifts-21.** A volunteer cannot sign up for a shift that has ended, or for a date range that contains one.
- **Shifts-45.** A coordinator can assign a human to a shift that has already ended, so that the record can be corrected.
- **Shifts-22.** Only a confirmed signup can be marked as a no-show, and only after the shift has ended.

### Rotas and shifts

- **Shifts-24.** A shift's minimum is zero or more, its maximum is at least one and not below the minimum, and a timed shift lasts longer than zero.
- **Shifts-25.** A shift can only be placed on a day inside its rota's [period](features/shift-management.md#days-in-each-period).
- **Shifts-26.** An all-day shift counts as 08:00 to 18:00 local time, ten hours, in every overlap check and hour total.
- **Shifts-46.** Work outside 08:00 to 18:00 local time needs a timed shift.
- **Shifts-27.** Generating shifts in bulk never changes existing shifts.
- **Shifts-47.** Generating shifts in bulk creates nothing if one value is invalid.

### Copying an event

- **Shifts-29.** Rotas copied from an earlier event start hidden.
- **Shifts-48.** Copying an earlier event copies no signup, availability, day off or camp set-up marker.
- **Shifts-30.** Copying skips any team that already has a rota in the active event, so running it again never overwrites a coordinator's work.

### Coordinator emails

- **Shifts-31.** A coordinator email goes only to humans with a pending or confirmed signup on the chosen rotas.
- **Shifts-49.** A coordinator email reaches each human only once, even across merged accounts.
- **Shifts-50.** A coordinator email never goes to a deleted account.
- **Shifts-32.** A coordinator email lists only the recipient's own shifts.
- **Shifts-33.** A coordinator email comes from the shared address of Humans.
- **Shifts-51.** Replies to a coordinator email go to the coordinator who sent it.
- **Shifts-34.** A team-wide email is sent only after the coordinator has seen the recipients for the audience they selected.

### Reports

- **Shifts-35.** Department coverage, the dashboard and workload never count more confirmed humans on a shift than its maximum.
- **Shifts-36.** A team has the same colour in every volunteer tracking export.
- **Shifts-37.** The summary by camp names a human's camp only to people who may see where that human camps.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active human with a name in their profile | Browse shifts and see who signed up; sign up and bail; save availability, preferred tags and what they are good at |
| Coordinator, or any role holding the shifts permission | On their own team and every team below it: run rotas and shifts, review signups, assign humans, mark no-shows, email volunteers. Also read the shift dashboard and the summary by camp |
| Shifts Admin | The same on every team; move rotas between teams; assign from the dashboard; edit and download volunteer tracking; read the workload and post-event reports |
| Board | Read every team's rotas and all the reports |
| Admin | Everything a Shifts Admin can do; open or close browsing, set the build phases, copy an earlier event |

The shifts permission is `Shifts.Manage`. Coordinators hold it through their team, and a role can be given it on its own. It reaches the teams below, never the parent or a sibling, and gives nothing on an inactive or system team.

## Negative Access Rules

- Coordinators **cannot** touch rotas or signups of a parent, sibling or other team.
- Coordinators **cannot** see the coordinator activity on the shift dashboard.
- Coordinators **cannot** assign humans from the shift dashboard.
- Coordinators **cannot** open volunteer tracking, the workload report or the post-event report.
- Board **cannot** change anything, or download volunteer tracking.
- Shifts Admin **cannot** copy an earlier event, because only Admin can.
- Shifts Admin **cannot** change the shift settings, because only Admin can.
- A human whose account is not active **cannot** sign themselves up.
- Someone's signups, build days and no-shows on their profile **are not** shown to other members, only to Admin, Shifts Admin and people holding the shifts permission on some team.
- Volunteer tracking downloads **never** contain legal names or emails.

## Concepts

- **Rota**: a team's group of shifts for one event, in one **period**: Build, Event, Strike or All.
- **Shift**: one piece of work on one day, with a minimum and a maximum number of humans.
- **Signup**: a human on a shift: pending, confirmed, refused, bailed, cancelled or no-show. See [signup states](features/shift-management.md#signup-states).
- **Range**: several days booked in one go.
- **Assigned**, or "voluntold": put on a shift by someone else instead of signing up.
- **Coverage gap**: a coming shift with fewer confirmed humans than its minimum.
- **Shift profile**: a volunteer's skills, languages and way of working. It holds no health or food answers.

## Triggers

- **Every signup, review, assignment, bail, removal and no-show** is audited.
- **Every change to a rota, a shift or volunteer tracking, and every volunteer tracking download,** is audited.
- **Approving or refusing a signup** notifies the volunteer, with the reason if it was refused.
- **Assigning a human to a shift** notifies that human.
- **Approving, refusing or assigning for shifts that have already ended** notifies nobody.
- **A coming shift falling below its minimum** alerts the team's coordinators once.
- **Filling a shift, deleting it or lowering the number of people it needs** removes the alert that it was below its minimum.
- **Every Monday morning** the coordinators of each team with something to report get their team's week in numbers.
- **Every Monday morning** Shifts Admins get one overview.
- **Copying an earlier event** tells the coordinators that their rotas are ready to check.
- **Copying an earlier event** writes an audit entry for each team.
- **Emailing a rota** writes one audit entry per send.
- **Deleting a rota or shift** is refused while someone is confirmed on it.
- **Deleting a rota or shift** also deletes its signups, and each pending one is audited as cancelled.
- **A confirmed signup** puts the human in the department's Google group for that event.
- **When an event is no longer active**, the Google groups for its shifts stay as they were.
- **Confirmed and pending signups** show in the volunteer's own calendar feed.
- **A data export** contains the human's signups, availability, shift profile, preferred tags, and what coordinators noted about their build days.
- **Erasing a member** cancels every pending signup, and every confirmed signup whose shift has not ended.
- **Erasing a member** deletes everything else Shifts holds about them, including the reasons written on their signups.
- **Erasing a member** keeps their signup records, with worked shifts still confirmed, because an association must keep a record of its activities.
- **Merging accounts** moves everything in Shifts to the surviving account.
- **Merging accounts that both have something in Shifts** keeps what the surviving account has, unless the other account has a stronger signup for the same shift.
- **When both merged accounts have a signup for the same shift**, confirmed is stronger than pending, and both are stronger than cancelled, bailed or refused.

## Architecture

**Owning services:** `ShiftManagementService` (rotas, shifts, dashboard), `ShiftSignupService` (signups, reviews, notices), `VolunteerTrackingService` and `VolunteerTrackingExportService` (build days and the download), `RotaCoordinatorMessageService` (emails), `WorkloadService`, `CachingShiftService`
**Owned tables:** `shift_rotas`, `shifts`, `shift_signups`, `shift_event_settings`, `shift_general_availabilities`, `shift_volunteer_event_profiles`, `shift_volunteer_build_statuses`, `shift_tags`, `shift_volunteer_tag_preferences`, `shift_rota_tags`
**Caching:** every rota, with its shifts and signups, is kept in memory and reloaded after each write. Profiles, availability and tags are read fresh. Every write goes through `CachingShiftService`, or old numbers stay on screen.

| Public interface | For |
|---|---|
| `IShiftService` | Reading shifts, who is on site, and who manages shifts |
| `IShiftSignups` | Signing up from Onboarding |
| `IShiftView` | One human's signups and availability |
| `IShiftsPageBanner` | A place for Cantina's reminder on the shift pages |

What the code does on purpose, and a change could easily break:

- **One lock covers every signup, assignment and approval**, from its checks to its save, so two people cannot take the last place.
- **All-day shifts store a placeholder time and length.** Read them through `GetAbsoluteStart`, `GetAbsoluteEnd` and `AllDayWindowHours`.
- **Colours in the download are worked out, not stored**, from the text form of the team's id and the order of the palette. Changing either recolours every team, and two teams may share a colour.
- **The dates come from Settings, for the event a rota belongs to**, which need not be the active one. There is no fallback copy here.
- **Reading one rota by id checks no visibility.** The caller must have found it through a filtered search.
- **A failed notice or audit after an email was sent must not cause a retry**, or everyone gets the email twice.
- **Early entry capacity only warns.** It never blocks a signup.
- **A department's Google group is claimed even when empty**, so the last person to bail is still removed. Two departments whose names give the same address get no group at all.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [shift management](features/shift-management.md), [volunteer tracking](features/47-volunteer-tracking.md), [who sees signups](features/shift-signup-visibility.md), [email a rota](features/email-a-rota.md), [preference wizard](features/shift-preference-wizard.md), [day filter](features/day-filter.md), [department coverage](features/department-coverage-pies.md), [post-event stats](features/post-event-stats.md), [workload](features/workload-dashboard.md), [coordinator roles](features/coordinator-roles.md)
