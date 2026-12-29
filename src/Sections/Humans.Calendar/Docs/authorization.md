<!-- freshness:triggers
  src/Sections/Humans.Calendar/Controllers/**
-->
<!-- freshness:flag-on-change
  The section's authorization posture: [Authorize] on CalendarController and the one [AllowAnonymous] feed action.
-->

# Calendar — Authorization

| Controller | Scope | Roles | Source |
|---|---|---|---|
| `CalendarController` | Class | `[Authorize]` (authenticated) | — |
| `CalendarFavouritesApiController` | Class | `[Authorize]` (authenticated; reads and changes only the caller's own favourites) | — |
| `ICalFeedApiController` | Action | `AllowAnonymous` | — (personal iCal feed at `/api/ical/{userId:guid}/{token:guid}.ics`; secret is the user's row in this section's `CalendarFeedTokens`; every refused address returns the same 404, so nothing tells an unknown user from a wrong token) |

`CalendarService` decides who may make an event public (`GetTeamsCallerCanPublishForAsync`): the team's coordinators,
its department's coordinators, Board and Admin. Anyone else's save goes through without changing whether it is public.
