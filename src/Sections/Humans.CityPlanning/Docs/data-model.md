<!-- freshness:triggers
  src/Sections/Humans.CityPlanning/Domain/**
  src/Sections/Humans.CityPlanning/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables City Planning owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# City Planning data model

The rules are in [CityPlanning.md](CityPlanning.md). All GeoJSON is stored as text.

## CityPlanningSettings

One event's schedule, switches, boundary and zones. An event without a row has none of them.

**Table:** `city_settings`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| EventSettingsId | Guid | The event (unique). |
| PlacementOverride | bool? | Column `IsPlacementOpen`. Null = follow the schedule, true = forced open, false = forced closed |
| OpenedAt | Instant? | When an admin last forced barrio placement open |
| ClosedAt | Instant? | When an admin last forced barrio placement closed |
| PlacementOpensOffset | int? | First open day, in days from the active event's gate opening (negative = before) |
| PlacementClosesOffset | int? | Last open day (inclusive), days from gate opening |
| PlacementChangeableUntilOffset | int? | Last day (inclusive) a lead may still adjust an existing polygon after the window closes |
| IsContainerPlacementOpen | bool | Whether barrio leads can place, annotate or clear their containers' placements |
| ContainerPlacementOpenedAt | Instant? | When container placement was last opened |
| ContainerPlacementClosedAt | Instant? | When container placement was last closed |
| LimitZoneGeoJson | text? | GeoJSON FeatureCollection — site boundary |
| OfficialZonesGeoJson | text? | GeoJSON FeatureCollection — named overlay zones |
| UpdatedAt | Instant | Last modification |

**Indexes:** unique `EventSettingsId`

## CampPolygon

A camp's current placement for one season.

**Table:** `city_camp_polygons`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CampSeasonId | Guid | Camps.CampSeason (scalar only); unique |
| GeoJson | text | GeoJSON Polygon/MultiPolygon, normally wrapped in a Feature |
| AreaSqm | double | Computed area in square meters |
| LastModifiedByUserId | Guid | Users.User (scalar only) |
| LastModifiedAt | Instant | Last modification |

**Indexes:** unique `CampSeasonId`

## CampPolygonHistory

One saved version of a placement.

**Table:** `city_camp_polygon_history`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CampSeasonId | Guid | Camps.CampSeason (scalar only) |
| GeoJson | text | GeoJSON snapshot |
| AreaSqm | double | Area at time of snapshot |
| ModifiedByUserId | Guid | Users.User (scalar only) |
| ModifiedAt | Instant | When this version was saved |
| Note | string (512) | Stored note text, including client notes and generated English text |
| IsGeneratedNote | bool? | Set for generated saves and restores whose notes can be localized |
| RestoredFrom | Instant? | Timestamp of the source version for a generated restore note |

**Indexes:** `(CampSeasonId, ModifiedAt)`
