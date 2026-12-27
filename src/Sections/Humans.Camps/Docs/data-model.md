<!-- freshness:triggers
  src/Sections/Humans.Camps/Domain/**
  src/Sections/Humans.Camps/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Camps owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Camps data model

The rules are in [Camps.md](Camps.md).

## Camp

The community, across all years.

**Table:** `camps`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Slug | string (256) | Unique; does not change when the camp is renamed |
| ContactEmail | string (256) | Never public |
| ContactPhone | string (64) | Never public |
| WebOrSocialUrl | string (512)? | Legacy; `Links` is used |
| Links | jsonb? | Website and social links |
| IsSwissCamp | bool | |
| HideHistoricalNames | bool | Hides past names on the camp page |
| TimesAtNowhere | int | How often the camp has taken part |
| CreatedByUserId | Guid | Users.User (scalar only) |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

## CampSeason

One camp's registration for one event.

**Table:** `camp_seasons`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CampId | Guid | FK → Camp |
| EventSettingsId | Guid | Settings' event (scalar only) |
| Name | string (256) | The camp's name this season |
| NameLockDate | LocalDate? | From this day (UTC) the name is fixed |
| NameLockedAt | Instant? | |
| Status | CampSeasonStatus | |
| BlurbLong | string (4000) | |
| BlurbShort | string (1000) | |
| Languages | string (256) | |
| AcceptingMembers | YesNoMaybe | |
| KidsWelcome | YesNoMaybe | |
| KidsVisiting | KidsVisitingPolicy | |
| KidsAreaDescription | string (2000)? | |
| HasPerformanceSpace | PerformanceSpaceStatus | |
| PerformanceTypes | string (1000)? | |
| Vibes | jsonb | List of CampVibe |
| AdultPlayspace | AdultPlayspacePolicy | |
| MemberCount | int | The number the camp states, not a count of memberships |
| SpaceRequirement | SpaceSize? | |
| SoundZone | SoundZone? | |
| ElectricalGrid | ElectricalGrid? | |
| ReviewedByUserId | Guid? | Users.User (scalar only) |
| ReviewNotes | string (2000)? | |
| ResolvedAt | Instant? | When it was last reviewed or closed |
| EeSlotCount | int | Early Entry slots; default 0 |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

**Indexes:** unique `(CampId, EventSettingsId)`; `Status`

## CampMember

A human's place in a camp for one season. Removed rows are kept.

**Table:** `camp_members`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CampSeasonId | Guid | FK → CampSeason |
| UserId | Guid | Users.User (scalar only) |
| Status | CampMemberStatus | |
| RequestedAt | Instant | |
| ConfirmedAt | Instant? | |
| ConfirmedByUserId | Guid? | Who accepted (scalar only) |
| RemovedAt | Instant? | Set when removed, refused, withdrawn or left |
| RemovedByUserId | Guid? | Scalar only |
| HasEarlyEntry | bool | Stays true on a removed row when the human had already entered |

**Indexes:** unique `(CampSeasonId, UserId) WHERE Status <> 'Removed'`

## CampRoleDefinition

The catalogue of roles every camp can fill.

**Table:** `camp_role_definitions`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Name | string (100) | Unique, ignoring case |
| Slug | string (60) | Used in the address and the Google Group `barrios-{year}-{slug}`; empty means no group |
| Description | string (2000)? | Markdown |
| SlotCount | int | Default 1; enforced by the service |
| MinimumRequired | int | Default 1; from 0 to SlotCount |
| SortOrder | int | |
| DeactivatedAt | Instant? | Null means in use; existing assignments stay |
| SpecialRole | CampSpecialRole | A system role allows changes to SlotCount and Description only |
| CreatedAt | Instant | |
| UpdatedAt | Instant | |

Slug has no unique index because it may be empty; the service checks it.

## CampRoleAssignment

A member holding a role for one season. Camp leads are in CampLead.

**Table:** `camp_role_assignments`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CampSeasonId | Guid | FK → CampSeason (cascade) |
| CampRoleDefinitionId | Guid | FK → CampRoleDefinition (restrict) |
| CampMemberId | Guid | FK → CampMember (cascade) |
| AssignedAt | Instant | |
| AssignedByUserId | Guid | Scalar only |

**Indexes:** unique `(CampSeasonId, CampRoleDefinitionId, CampMemberId)`

## CampLead

A human leading a camp, in every season.

**Table:** `camp_leads`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CampId | Guid | FK → Camp (cascade) |
| UserId | Guid | Users.User (scalar only) |
| AssignedAt | Instant | |
| AssignedByUserId | Guid | Scalar only |

**Indexes:** unique `(CampId, UserId)`

## CampingPlan

A human's own answer to where they camp at an event.

**Table:** `camping_plans`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| EventSettingsId | Guid | Settings' event (scalar only) |
| UserId | Guid | Users.User (scalar only) |
| Choice | CampingChoice | Named, Free or Decline |
| Visibility | CampingVisibility | Private, Group or Everyone |
| CampMemberId | Guid? | FK → CampMember (cascade); set for Named, so a later request cannot reuse the consent |

**Indexes:** unique `(EventSettingsId, UserId)`

## CampImage

A picture on the camp page. The file is stored under `uploads/camps/{campId}/`.

**Table:** `camp_images`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CampId | Guid | FK → Camp |
| FileName | string (256) | |
| StoragePath | string (512) | |
| ContentType | string (64) | JPEG, PNG or WebP |
| SortOrder | int | |
| UploadedAt | Instant | |

At most five per camp, 10 MB each.

## CampHistoricalName

A name the camp used before.

**Table:** `camp_historical_names`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| CampId | Guid | FK → Camp |
| Name | string (256) | |
| Year | int? | |
| Source | CampNameSource | Typed in, or kept from a rename |
| CreatedAt | Instant | |

## CampEventSettings

What Camps needs to know per event. No row means registration is closed.

**Table:** `camp_event_settings`

| Property | Type | Notes |
|----------|------|-------|
| EventSettingsId | Guid | PK; Settings' event (scalar only) |
| RegistrationOpen | bool | |
| RegistrationInfo | text? | Markdown at the top of the Register page |
| FreeWaterUrl | text? | HTTPS only, up to 2,048 characters |
| FreeCampingMapUrl | text? | HTTPS only, up to 2,048 characters |
| FreeCampingGuide | text? | Plain text, up to 8,000 characters |

## CampSettings

One row with only an `Id`. The active event and the Early Entry start come from Settings.

**Table:** `camp_settings`

## Enums

All are stored as text.

| Enum | Values |
|------|--------|
| CampSeasonStatus | Pending, Active, Full, Rejected, Withdrawn |
| CampMemberStatus | Pending, Active, Removed |
| CampSpecialRole | None, Lead, Workshop |
| CampVibe | Adult, ChillOut, ElectronicMusic, Games, Queer, Sober, Lecture, LiveMusic, Wellness, Workshop |
| CampNameSource | Manual, NameChange |
| YesNoMaybe | Yes, No, Maybe |
| KidsVisitingPolicy | Yes, DaytimeOnly, No |
| PerformanceSpaceStatus | Yes, No, WorkingOnIt |
| AdultPlayspacePolicy | Yes, No, NightOnly |
| SpaceSize | Sqm150, Sqm300, Sqm450, Sqm600, Sqm800, Sqm1000, Sqm1200, Sqm1500, Sqm1800, Sqm2200, Sqm2800 |
| SoundZone | Blue, Green, Yellow, Orange, Red, Surprise |
| ElectricalGrid | Yellow, Red, Norg, OwnSupply, Unknown |
