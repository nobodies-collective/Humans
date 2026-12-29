<!-- freshness:triggers
  src/Sections/Humans.Camps/Controllers/**
-->
<!-- freshness:flag-on-change
  The pages and actions of Camps: review when a route is added, renamed or removed.
-->

# Camps routes

The rules are in [Camps.md](Camps.md); who may call what is in [authorization.md](authorization.md).

Every address below also works with `/Barrios` for `/Camps` and `/api/barrios` for `/api/camps`.

## Public and member pages

| Route | What it is |
|---|---|
| `/Camps` | Directory |
| `/Camps/{slug}` | A camp's page |
| `/Camps/{slug}/Season/{eventSettingsId}` | The camp's page for one event |
| `/Camps/{slug}/Contact` | Write to the camp |
| `/Camps/Register` | Register a camp |
| `/Camps/{slug}/Members/*` | Ask to join, withdraw, leave; leads accept, refuse, add and remove |
| `/FreeCamping` | Free Camping guide, links and directory |
| `/FreeCamping/Plan` | Save my camping plan (from my profile) |

## Camp lead pages

| Route | What it is |
|---|---|
| `/Camps/{slug}/Edit` | Season details, images and past names |
| `/Camps/{slug}/Edit/Members` | Members, roles and Early Entry |
| `/Camps/{slug}/Members/{campMemberId}/EarlyEntry` | Give or take back Early Entry |
| `/Camps/{slug}/Roles/*` | Take somebody out of a role that has not moved to Roles yet |
| `/Camps/{slug}/Images/*`, `/Camps/{slug}/HistoricalNames/*` | Images and past names |
| `/Camps/{slug}/OptIn/{eventSettingsId}` | Come back for an open event |
| `/Camps/{slug}/Withdraw/{seasonId}`, `/Camps/{slug}/MarkFull/{seasonId}` | Withdraw a season, or mark it Full |

## Admin pages

| Route | What it is |
|---|---|
| `/Camps/Admin` | Registrations, name-lock dates, Early Entry slots |
| `/Camps/Admin/{Approve,Reject,Reactivate,Delete}/*` | Season review, and deleting a camp |
| `/Camps/Admin/SetNameLockDate`, `/Camps/Admin/SetCampSeasonEeSlotCount/{seasonId}` | Name-lock date and Early Entry slots |
| `/Camps/Admin/Roles`, `/Camps/Admin/Roles/{slug}` | Role catalogue, and who holds a role in every camp |
| `/Camps/Admin/SeedSystemRoles` | Create the system roles if they are missing |
| `/Camps/Admin/Compliance` | Which camps have filled their required roles |
| `/Camps/Admin/Export` | CSV download |
| `/Settings#barrios` | Open and close registration, Register page text; posts to `/Camps/Admin/{OpenSeason,CloseSeason,RegistrationInfo}` |
| `/FreeCamping/Settings/{eventSettingsId}` | Free Camping links and guide; posted from the Settings page |

## API and assistant

| Route | What it is |
|---|---|
| `/api/camps/{year}` | Public camps for a year, no sign-in |
| `/api/camps/{year}/placement` | Their space, sound and power needs, no sign-in |
| MCP tool `camps` | The same directory for signed-in humans, without contact details |
