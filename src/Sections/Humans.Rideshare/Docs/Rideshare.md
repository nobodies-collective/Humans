<!-- freshness:triggers
  src/Sections/Humans.Rideshare/**
  tests/Humans.Rideshare.Tests/RideshareArchitectureTests.cs
  src/Humans.Base/Constants/RoleNames.cs
  src/Humans.Base/Authorization/PolicyNames.cs
  src/Sections/Humans.Rideshare/RideshareNotificationSources.cs
  src/Humans.Base/Audit/IAuditLogService.cs
  src/Sections/Humans.Settings/Contracts/ISettingsService.cs
  src/Sections/Humans.Notifications/Contracts/INotificationEmitter.cs
  src/Humans.Base/Users/IUserService.cs
  src/Humans.Base/Users/UserInfo.cs
  src/Humans.Base/Users/IUserMerge.cs
  src/Humans.Base/Gdpr/IUserDataContributor.cs
-->
<!-- freshness:flag-on-change
  The interest-always-anchors-to-a-trip rule, seats/matched derivation, the route-frozen-at-save
  posture, the decline-privacy and roster-visibility invariants, and the GDPR export/erasure
  wiring — review when Rideshare services, entities, or controllers change.
-->

# Rideshare

## Purpose

Rideshare helps members find each other to travel to and from the burn. Drivers post a ride, others post that they need one, and a map shows who goes where and when. From there people arrange it between themselves.

**What good looks like.** Someone without a car finds a ride from near their city in a few minutes, and a driver fills empty seats with other members. Everybody can say no without explaining.

**Deliberate choices.** People choose each other; Humans never matches them. The driver decides who gets in. A "no" is passed on neutrally and no reason is asked or kept. Places are meant to be cities, not home addresses. A ride there and the ride back are posted together, then live their own lives.

**Out of scope.** Bookings, payments, automatic matching, driver ratings, and rides for people who are not members.

## Invariants

- **Rideshare-31.** People choose each other; Humans never matches them.
- **Rideshare-3.** Who was accepted into a ride is never shown on the ride board.
- **Rideshare-6.** Rides and requests ask for a city, never a home address.
- **Rideshare-14.** The driver decides who gets a seat in their ride, and the rider decides whether to accept an offered ride.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active human | See the board; post, change and cancel their own rides and requests; ask, offer, accept, decline and withdraw |
| Rideshare Admin, Admin | Set the destination and travel dates; see the season's numbers and, per day, every ride with its accepted riders |
| Board | Read the same admin pages |

## Concepts

- **Ride**: one driver, one direction, one or more travel days, with seats and luggage space.
- **Request**: someone who needs a ride, with a pickup place, a day and a number of people.
- **Interest**: a rider asking for seats, or a driver offering their ride to a request. It is a message with an answer, not a booking.
- **Full**: no free seats left. **Matched**: a request with an accepted ride that still fits.

## Triggers

- **Cancelling a ride or request** notifies everyone who was accepted or is still waiting.

## Architecture

**Owning services:** `RideshareService`, `CachingRideshareService`
**Owned tables:** `rideshare_trips`, `rideshare_requests`, `rideshare_interests`, `rideshare_settings`
**Caching:** one copy of everything per event in memory, cleared after every change here and when Settings changes the event.

No other section calls Rideshare; only its role and policy names are public.

What the code does on purpose, and a change could easily break:

- **The route is worked out once, when the ride is saved**, and again only when its places or direction change or it had none. A later change of destination does not move saved routes.
- **A ride is saved even when the mapping service is down.** The map then draws a straight line.
- **The list works without the map**, so people can still answer when the map fails to load.
- **Requests to the mapping service are not logged**, because its address contains our key.
- **One lock covers asking, answering and editing.** Without it two riders could take the last seat.
- **An interest always hangs on a ride, also when it answers a request.** So a driver's answers must be deleted before the request they answer: on their own they would look like the driver asking for a seat in their own ride.
- **Free seats and matches are never stored**, only counted, so they cannot be wrong.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [the board](features/rideshare-board.md)
