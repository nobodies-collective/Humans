<!-- freshness:triggers
  src/Sections/Humans.Containers/Domain/**
  src/Sections/Humans.Containers/Data/Configurations/**
  src/Sections/Humans.Containers/Services/Service.cs
-->
<!-- freshness:flag-on-change
  The tables Containers owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Containers data model

The rules are in [Containers.md](Containers.md).

## Container

One physical box.

**Table:** `containers`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CampId | Guid? | Camps.Camp (scalar only); empty for department containers |
| DepartmentId | Guid? | Teams.Team (scalar only); empty for camp containers |
| RegistrationNumber | string? | max 32; trimmed and upper-cased, letters and digits only; the service keeps it unique |
| Name | string | max 256; required; must not contain `<`, `>` or `$` |
| Description | string? | max 2000 |
| ImageStoragePath | string? | Legacy single photo, max 512; only ever cleared |
| ImageContentType | string? | Legacy, max 64 |
| ImageFileName | string? | Legacy, max 256 |
| CreatedAt | Instant | Set on create |
| UpdatedAt | Instant | Updated on every write |

**Indexes:** `CampId`

## ContainerImage

A photo of a container: JPEG, PNG or WebP, up to 10 MB.

**Table:** `container_images`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK; never `Guid.Empty`, which stands for the legacy photo |
| ContainerId | Guid | FK → Container (cascade) |
| StoragePath | string | max 512; relative path from `wwwroot/` |
| ContentType | string | max 64 |
| FileName | string | max 256 |
| SortOrder | int | New photos go last |
| CreatedAt | Instant | |

**Indexes:** `ContainerId`

## ContainerPlacement

Where a container stands at one event.

**Table:** `container_placements`

| Property | Type | Notes |
|----------|------|-------|
| ContainerId | Guid | PK, part 1; no database constraint |
| Year | int | PK, part 2; the event's year |
| EventSettingsId | Guid? | Settings' event (scalar only); null only on old rows |
| LocationGeoJson | text? | GeoJSON Feature: the footprint, with `center_lng`, `center_lat` and `rotation_degrees`. Null = not placed |
| PlacementNotes | string? | max 5000 |
| PlacementImageStoragePath | string? | max 512 |
| PlacementImageContentType | string? | max 64 |
| PlacementImageFileName | string? | max 256 |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

**Indexes:** `Year`; `EventSettingsId`
