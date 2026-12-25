<!-- freshness:triggers
  src/Sections/Humans.Shifts/Controllers/**
-->
<!-- freshness:flag-on-change
  The pages and actions of Shifts: review when a route is added, renamed or removed.
-->

# Shifts routes

Who may use them: [authorization](authorization.md). `/Shifts/Admin/EarlyEntry` is [Early Entry's](../../Humans.EarlyEntry/Docs/EarlyEntry.md) page.

## Volunteers, under `/Shifts`

| Page | Shows |
|------|-------|
| `/` | Shifts to browse, filtered by department, date, period or tag |
| `/Mine` | The volunteer's own signups and availability |
| `/ShiftInfo` | [Preference wizard](features/shift-preference-wizard.md) |

| Action (POST) | Does |
|---------------|------|
| `/ToggleDay` | Signs up for or bails from one day, without reloading the page |
| `/Bail`, `/BailRange` | Bails one signup or a whole range |
| `/Mine/Availability`, `/Preferences/Tags`, `/ShiftInfo` | Saves availability, preferred tags, or the shift profile |

## Coordinators, under `/Teams/{slug}/Shifts`

| Page | Shows |
|------|-------|
| `/` | The team's rotas, shifts and pending requests |
| `/Email`, `/Rotas/{rotaId}/Email` | [Email](features/email-a-rota.md) to several rotas or to one |
| `/SearchVolunteers`, `/Tags/Search` | Search results for the forms |

| Action (POST) | Does |
|---------------|------|
| `/Rotas`, `/Rotas/{rotaId}`, `/Rotas/{rotaId}/Delete` | Creates, edits or deletes a rota |
| `/Rotas/{rotaId}/ToggleVisibility`, `/Rotas/{rotaId}/Move` | Shows or hides it; moves it to another team |
| `/Rotas/{rotaId}/ConfigureStaffing`, `/Rotas/{rotaId}/GenerateShifts` | Creates shifts in bulk, all-day or timed |
| `/Shifts`, `/Shifts/{shiftId}`, `/Shifts/{shiftId}/Delete` | Creates, edits or deletes a shift |
| `/Signups/{signupId}/Approve`, `/Refuse`, `/NoShow`, `/Remove` | Decides on one signup |
| `/ApproveRange`, `/RefuseRange`, `/BailRange` | Decides on a range |
| `/Voluntell`, `/VoluntellRange` | Assigns a human to one shift or a range |
| `/Tags/Create` | Adds a tag |
| `/Email`, `/Rotas/{rotaId}/Email` | Sends the message |

## Reports and administration, under `/Shifts`

| Page | Shows |
|------|-------|
| `/Dashboard` | Staffing across departments |
| `/Dashboard/PostEventStats` | [No-shows and completion](features/post-event-stats.md) |
| `/Dashboard/VolunteerTracking`, `/Dashboard/VolunteerTracking/ExportXlsx` | [Volunteer tracking](features/47-volunteer-tracking.md) and its download |
| `/Dashboard/SearchVolunteers` | Search results for assigning |
| `/Summary`, `/Summary/{teamSlug}`, `/Summary/{teamSlug}/{rotaGuid}` | Confirmed hours per human and camp, for everything, a team or a rota |
| `/Admin/Workload` | [Hours per human and team](features/workload-dashboard.md) |
| `/Admin/Copy` | Copy an earlier event's rotas |

| Action (POST) | Does |
|---------------|------|
| `/Dashboard/Voluntell` | Assigns a human to a shift |
| `/Dashboard/VolunteerTracking/SetCampSetup`, `ClearCampSetup`, `SetDayOff`, `ClearDayOff`, `SetAvailabilityDay`, `ClearAvailabilityDay` | Changes one volunteer's build days |
| `/Admin/Copy` | Copies the chosen event into the active one |
| `/Settings` | Saves the Shifts tab of `/Settings` |
