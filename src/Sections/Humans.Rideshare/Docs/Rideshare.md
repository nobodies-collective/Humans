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

### Access and privacy

- **Rideshare-1.** Only signed-in members with access to the app can see the ride board.
- **Rideshare-19.** Every ride, ride request and reply is tied to a member.
- **Rideshare-2.** Only the member who posted a ride or request can change or cancel it.
- **Rideshare-20.** A cancelled ride or request cannot be changed.
- **Rideshare-3.** Only the driver of a ride, Rideshare Admin, Board and Admin can see who was accepted into the ride.
- **Rideshare-21.** The ride board never shows who was accepted into a ride.
- **Rideshare-4.** Only Rideshare Admin and Admin can set the destination and travel dates.
- **Rideshare-5.** Declining a seat request or an offered ride asks for no reason and stores none.
- **Rideshare-22.** Someone whose seat request or offered ride is declined sees a neutral message.
- **Rideshare-6.** The ride and request forms ask for a city, never a home address, because the place is posted and sent to the mapping service.
- **Rideshare-23.** A member can always change the details on a ride or request that were filled in from their profile.

### Posting

- **Rideshare-7.** Every ride, request and interest belongs to one event.
- **Rideshare-24.** The ride board shows only the active event.
- **Rideshare-25.** Without an active event, nobody can post a ride or request.
- **Rideshare-8.** A driver can offer a ride only after the destination and travel dates are set.
- **Rideshare-26.** A rider can post a request for a ride even before the destination and travel dates are set.
- **Rideshare-9.** Offering a ride also posts a second ride for the way back.
- **Rideshare-27.** Changing or cancelling a ride leaves the ride in the other direction unchanged.
- **Rideshare-10.** A driver cannot offer fewer seats than they have already promised.

### Finding and answering

- **Rideshare-11.** A ride is shown on the ride board only while it still has room.
- **Rideshare-28.** The ride board shows every request that is still open, also when the person already found a ride.
- **Rideshare-12.** Nobody can ask for a seat in their own ride, or answer their own request.
- **Rideshare-13.** A driver can answer a request only with their own ride for the same event, in the same direction and on the day the rider wants.
- **Rideshare-14.** The driver decides who gets a seat in a ride they posted.
- **Rideshare-29.** The rider decides whether to accept an offer on a request they posted.
- **Rideshare-15.** Nobody can be accepted without enough free seats, or once the ride or request no longer fits.
- **Rideshare-16.** Both the driver and the rider can withdraw a seat request or an offered ride, even after it was accepted.
- **Rideshare-30.** When a driver or rider withdraws after acceptance, the seats become free again.
- **Rideshare-17.** A rider can have only one unanswered question on the same ride.
- **Rideshare-18.** A driver cannot offer the same ride twice on one request while the first offer is unanswered.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active human | See the board; post, change and cancel their own rides and requests; ask, offer, accept, decline and withdraw |
| Rideshare Admin, Admin | Set the destination and travel dates; see the season's numbers and, per day, every ride with its accepted riders |
| Board | Read the same admin pages |

## Negative Access Rules

- Visitors who are not signed in **cannot** see anything in Rideshare.
- Nobody **can** accept or decline on someone else's ride or request, Admin included.
- Board **cannot** change the settings.
- Members **cannot** see who travels in someone else's ride.

## Concepts

- **Ride**: one driver, one direction, one or more travel days, with seats and luggage space.
- **Request**: someone who needs a ride, with a pickup place, a day and a number of people.
- **Interest**: a rider asking for seats, or a driver offering their ride to a request. It is a message with an answer, not a booking.
- **Full**: no free seats left. **Matched**: a request with an accepted ride that still fits.

## Triggers

- **Asking for a seat or answering a request** notifies the member who posted the ride or request.
- **A seat request or an offered ride** stays in the things to do of the member who must answer until they answer.
- **Accepting or declining a seat request or an offered ride** notifies the member who asked or offered.
- **Cancelling a ride or request** notifies everyone who was accepted or is still waiting, without a reason.
- **Withdrawing an accepted seat** notifies the other side without a reason, whether the rider or the driver withdraws.
- **Withdrawing an unanswered question** notifies nobody.
- **Saving the settings** writes an audit entry; nothing else here does.
- **A data export** contains the member's own rides, ride requests and interests.
- **Erasing a member** deletes their rides, ride requests and interests, with every interest in their rides.
- **Merging accounts** moves everything to the surviving account and drops an interest that would now be in their own ride, or a duplicate open one.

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
