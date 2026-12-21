<!-- freshness:triggers
  src/Sections/Humans.Rideshare/Domain/**
  src/Sections/Humans.Rideshare/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Rideshare owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Rideshare data model

The rules are in [Rideshare.md](Rideshare.md).

Ids of members are scalar; the database has no foreign key to users. All enums are stored as text. "Not stored" values are worked out when read.

## RideshareTrip

**Table:** `rideshare_trips`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | index; the driver |
| Year | int | index; the event's year at creation |
| EventSettingsId | Guid? | index; the event; null on old rows that never got one |
| Direction | RideshareDirection | string(50) |
| MemberPlaceLabel | string | max 256, required |
| MemberLatitude | double | required |
| MemberLongitude | double | required |
| WaypointsJson | string? | text; JSON array of `{label, latitude, longitude}`; null/empty = direct |
| RouteGeoJson | string? | text; a GeoJSON geometry (LineString), or null when routing was unavailable |
| DepartureDate | LocalDate | required |
| ExpectedDurationDays | int | required, ≥ 1 |
| OvernightPlan | string? | max 1000 |
| VehicleType | VehicleType | string(50) |
| SeatsOffered | int | required |
| LuggageCapacity | LuggageSize | string(50) |
| CapacityNote | string? | max 500 |
| Restrictions | string? | max 500 |
| CostNote | string? | max 500 |
| WillingToDetour | bool | required |
| CostSharing | CostSharing | string(50) |
| LinkedTripId | Guid? | the paired leg; for display only |
| Status | TripStatus | string(50) |
| CreatedAt | Instant | required |
| UpdatedAt | Instant | required |

Not stored: `SeatsRemaining`, `IsFull`, travel-date coverage and `IsJoinable`.

## RideshareRequest

**Table:** `rideshare_requests`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| UserId | Guid | index; the rider |
| Year | int | index |
| EventSettingsId | Guid? | index; as on trips |
| Direction | RideshareDirection | string(50) |
| PickupPlaceLabel | string | max 256, required |
| PickupLatitude | double | required |
| PickupLongitude | double | required |
| DesiredDate | LocalDate | required |
| PartySize | int | required |
| LuggageLoad | LuggageSize | string(50) |
| CanContributeToFuel | bool | required |
| Notes | string? | max 1000 |
| Status | RequestStatus | string(50) |
| CreatedAt | Instant | required |
| UpdatedAt | Instant | required |

Not stored: `IsMatched`.

## RideshareInterest

**Table:** `rideshare_interests`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| FromUserId | Guid | index; who asked or offered |
| TripId | Guid | required: FK to `rideshare_trips`, deleted with it |
| RequestId | Guid? | FK to `rideshare_requests`, emptied when it goes; the request this answers |
| Seats | int | how many people this interest is for |
| Message | string? | max 1000 |
| Status | InterestStatus | string(50) |
| CreatedAt | Instant | required |
| RespondedAt | Instant? | set on accept/decline |

## RideshareSettings

**Table:** `rideshare_settings`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Year | int | indexed; the event's year |
| EventSettingsId | Guid? | indexed; one row per event, kept by the code, not the database |
| DestinationLabel | string | max 200, required |
| DestinationLatitude | double | required |
| DestinationLongitude | double | required |
| InboundWindowStart | LocalDate | required |
| InboundWindowEnd | LocalDate | required |
| OutboundWindowStart | LocalDate | required |
| OutboundWindowEnd | LocalDate | required |
| UpdatedAt | Instant | required |

## RideshareDirection

| Value | Int | Description |
|-------|-----|-------------|
| Inbound | 0 | Travelling to the burn |
| Outbound | 1 | Travelling from the burn |

## VehicleType

| Value | Int | Description |
|-------|-----|-------------|
| Car | 0 | |
| Van | 1 | |
| Other | 2 | |

## LuggageSize

| Value | Int | Description |
|-------|-----|-------------|
| Minimal | 0 | A bag or two |
| Moderate | 1 | A few bags |
| Lots | 2 | A trunkful / big gear |
| Huge | 3 | Van / half-a-pickup load |

## CostSharing

| Value | Int | Description |
|-------|-----|-------------|
| Free | 0 | |
| ShareFuel | 1 | |
| Other | 2 | |

## TripStatus

| Value | Int | Description |
|-------|-----|-------------|
| Active | 0 | Joinable while not full |
| Cancelled | 1 | Withdrawn by the driver |

## RequestStatus

| Value | Int | Description |
|-------|-----|-------------|
| Active | 0 | |
| Cancelled | 1 | Withdrawn by the rider |

## InterestStatus

| Value | Int | Description |
|-------|-----|-------------|
| Pending | 0 | Awaiting the posting owner's decision |
| Accepted | 1 | Seats taken |
| Declined | 2 | No seat taken |
| Withdrawn | 3 | Pulled by the author or the posting owner |
