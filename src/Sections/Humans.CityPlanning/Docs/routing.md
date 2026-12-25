<!-- freshness:triggers
  src/Sections/Humans.CityPlanning/Controllers/**
  src/Sections/Humans.CityPlanning/Services/CityPlanningHub.cs
-->
<!-- freshness:flag-on-change
  The pages, API and live channel of City Planning: review when a route is added, renamed or removed.
-->

# City Planning routes

The rules are in [CityPlanning.md](CityPlanning.md); who may call what is in [authorization.md](authorization.md). Without an active event the map pages, the admin page and the map state answer "not found".

| Page | Shows |
|---|---|
| `/CityPlanning` | Overview map: placed camps and containers |
| `/CityPlanning/BarrioMap` | Camp placements, with drawing for those who may |
| `/CityPlanning/ContainerMap/{eventId}` | Placing containers |
| `/CityPlanning/BarrioMap/Admin` | Boundary, zones, import and export |
| `/CityPlanning/BarrioMap/Admin/Containers/{eventId}` | The event's containers and the placement switch |
| `/CityPlanning/BarrioMap/Admin/Containers/{eventId}/Print` | One sheet per placed container |
| `/Settings#city-planning` | Placement schedule, and forcing it open or closed |

Admin actions, all under `/CityPlanning/BarrioMap/Admin`:

| Action | Does |
|---|---|
| `POST /OpenPlacement`, `/ClosePlacement`, `/FollowPlacementSchedule` | Force placement open or closed, or follow the schedule again |
| `POST /UpdatePlacementSchedule` | Set the schedule |
| `POST /OpenContainerPlacement`, `/CloseContainerPlacement` | The container switch |
| `/UploadLimitZone`, `/DownloadLimitZone`, `/DeleteLimitZone` | Site boundary |
| `/UploadOfficialZones`, `/DownloadOfficialZones`, `/DeleteOfficialZones` | Official zones |
| `POST /Containers/{eventId}/Barrios/{campId}/Create` | Add a container for a camp |
| `POST /Containers/{eventId}/{id}/Edit`, `/Delete` | Change or delete a container |

A camp lead's own container pages are in Containers, at `/Camp/{slug}/Containers`.

API, under `/api/city-planning`:

| Route | Does |
|---|---|
| `GET /state?eventId=` | Everything the barrio map needs; the active event by default |
| `PUT /camp-polygons/{campSeasonId}` | Save a placement |
| `GET /camp-polygons/{campSeasonId}/history` | Versions, newest first |
| `POST /camp-polygons/{campSeasonId}/restore/{historyId}` | Restore a version |
| `GET /export.geojson?eventId=` | Export the camp placements |
| `GET /containers/{eventId}` | Container placements |
| `GET /containers/{eventId}/export.geojson` | Export container placements: all for a map admin, their own for a lead |
| `PUT`, `DELETE /containers/{id}/placement/{eventId}` | Place or clear a container |
| `PUT /containers/{id}/placement/{eventId}/notes` | Notes and sketch |

Live channel: `/hubs/city-planning` sends saved placements, and the pointer and burner name of others on the map.
