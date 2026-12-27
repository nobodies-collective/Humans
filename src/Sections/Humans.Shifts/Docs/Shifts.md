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

- **Shifts-1.** The team that needs the help runs its own rotas.
- **Shifts-8.** Everyone who can browse shifts sees who is signed up for a shift.
- **Shifts-11.** Only the rota's policy decides whether a signup waits for approval; missing consents never hold it back.
- **Shifts-14.** A signup or assignment that overlaps the human's confirmed shifts is refused.
- **Shifts-20.** Once early entry closes, volunteers can no longer change their signups for shifts before the gate opens.
- **Shifts-29.** Copying an earlier event makes hidden rotas, copies no signups, and skips every team that already has a rota.
- **Shifts-10.** A shift never takes more people than its maximum.
- **Shifts-35.** Coverage counts per shift, so a crowded shift never hides an empty one.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active human with a name in their profile | Browse shifts and see who signed up; sign up and bail; save availability, preferred tags and what they are good at |
| Coordinator, or any role holding the shifts permission | On their own team and every team below it: run rotas and shifts, review signups, assign humans, mark no-shows, email volunteers. Also read the shift dashboard and the summary by camp |
| Shifts Admin | The same on every team; move rotas between teams; assign from the dashboard; edit and download volunteer tracking; read the workload and post-event reports |
| Board | Read every team's rotas and all the reports |
| Admin | Everything a Shifts Admin can do; open or close browsing, set the build phases, copy an earlier event |

The shifts permission is `Shifts.Manage`. Coordinators hold it through their team, and a role can be given it on its own. It reaches the teams below, never the parent or a sibling, and gives nothing on an inactive or system team.

## Concepts

- **Rota**: a team's group of shifts for one event, in one **period**: Build, Event, Strike or All.
- **Shift**: one piece of work on one day, with a minimum and a maximum number of humans.
- **Signup**: a human on a shift: pending, confirmed, refused, bailed, cancelled or no-show. See [signup states](features/shift-management.md#signup-states).
- **Range**: several days booked in one go.
- **Assigned**, or "voluntold": put on a shift by someone else instead of signing up.
- **Coverage gap**: a coming shift with fewer confirmed humans than its minimum.
- **Shift profile**: a volunteer's skills, languages and way of working. It holds no health or food answers.

## Triggers

- **Erasing a member** cancels their coming signups but keeps the record of the shifts they worked, as an association must.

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
