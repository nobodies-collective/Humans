<!-- freshness:triggers
  src/Sections/Humans.Shifts/Domain/**
  src/Sections/Humans.Shifts/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Shifts owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Shifts data model

The rules are in [Shifts.md](Shifts.md).

Ids of members and teams are scalar: no foreign key leaves this section. A day is stored as an offset from the day the gates open, which is day 0. All enums are stored as text.

## EventSettings

**Table:** `shift_event_settings`

Shifts' own settings per event; the dates are in Settings.

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK; the event's id in Settings |
| SubPeriodFirstCrewStart | int? | Day offset; -25 when empty |
| SubPeriodSetupWeekStart | int? | -16 when empty |
| SubPeriodPreEventWeekStart | int? | -9 when empty |
| SubPeriodFinishingWeekendStart | int? | -4 when empty |
| IsShiftBrowsingOpen | bool | |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

## Rota

**Table:** `shift_rotas`; index on `(EventSettingsId, TeamId)`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| EventSettingsId | Guid | FK to EventSettings |
| TeamId | Guid | Teams.Team (scalar only) |
| Name | string | Max 256 |
| Description | string? | Max 2000 |
| Priority | ShiftPriority | Weighs in [urgency](features/shift-management.md#urgency) |
| Policy | SignupPolicy | |
| Period | RotaPeriod | |
| PracticalInfo | string? | Max 2000; Markdown |
| IsVisibleToVolunteers | bool | True by default |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

`shift_rota_tags` joins rotas and tags.

## Shift

**Table:** `shifts`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| RotaId | Guid | FK; deleted with the rota |
| Description | string? | Max 2000 |
| DayOffset | int | |
| StartTime | LocalTime | Event time; placeholder on all-day shifts |
| Duration | Duration | Stored in seconds; placeholder on all-day shifts |
| IsAllDay | bool | |
| MinVolunteers | int | |
| MaxVolunteers | int | |
| AdminOnly | bool | Hidden from volunteers |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

## ShiftSignup

**Table:** `shift_signups`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | The volunteer |
| ShiftId | Guid | FK |
| Status | SignupStatus | See [signup states](features/shift-management.md#signup-states) |
| Enrolled | bool | True when someone else assigned them |
| EnrolledByUserId | Guid? | |
| ReviewedByUserId | Guid? | |
| ReviewedAt | Instant? | Empty on a system cancellation |
| StatusReason | string? | Max 1000; cleared on erasure |
| SignupBlockId | Guid? | Shared by the days of one range |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

## GeneralAvailability

**Table:** `shift_general_availabilities`; unique on `(UserId, EventSettingsId)`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | |
| EventSettingsId | Guid | |
| AvailableDayOffsets | List&lt;int&gt; | jsonb |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

## VolunteerBuildStatus

**Table:** `shift_volunteer_build_statuses`; unique on `(UserId, EventSettingsId)`

What coordinators note about a volunteer's build days. See [volunteer tracking](features/47-volunteer-tracking.md).

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | |
| EventSettingsId | Guid | FK; deleted with the event |
| BarrioSetupStartDate | LocalDate? | The day they move to setting up their camp |
| Notes | string? | Max 500 |
| SetByUserId | Guid? | Who set the camp date |
| SetAt | Instant? | |
| DayOffs | List&lt;DayOffEntry&gt; | jsonb: DayOffset, Reason (max 200), MarkedByUserId, MarkedAt |

## VolunteerEventProfile

**Table:** `shift_volunteer_event_profiles`; unique on `UserId`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | |
| Skills | List&lt;string&gt; | jsonb |
| Quirks | List&lt;string&gt; | jsonb; work style and one time preference |
| Languages | List&lt;string&gt; | jsonb |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

The choices are in the [preference wizard](features/shift-preference-wizard.md#the-choices).

## ShiftTag

**Table:** `shift_tags`: `Id` and `Name` (max 100, unique). It starts with a small seeded set.

## VolunteerTagPreference

**Table:** `shift_volunteer_tag_preferences`: `Id`, `UserId`, `ShiftTagId` (FK, deleted with the tag); unique on `(UserId, ShiftTagId)`.

## Enums

| Enum | Values |
|------|--------|
| ShiftPriority | Normal 0, Important 1, Essential 2 |
| SignupPolicy | Public 0, RequireApproval 1 |
| RotaPeriod | Build 0, Event 1, Strike 2, All 3 |
| SignupStatus | Pending 0, Confirmed 1, Refused 2, Bailed 3, Cancelled 4, NoShow 5 |

BuildSubPeriod is worked out, never stored. A build day belongs to the last of First crew, Set-up week, Pre-event week and Finishing weekend that has started; earlier days belong to none.
