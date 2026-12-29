# Calendar — Data Access

## Calendar

Project: `src/Sections/Humans.Calendar` — services under `Services/`,
repository under `Data/`. **DbContext:** `CalendarDbContext`.
`CalendarRepository` injects `IDbContextFactory<CalendarDbContext>`
directly. Owns `CalendarEvents`, `CalendarEventExceptions`,
`CalendarEventFavourites`, `CalendarFeedTokens`. The inner
`ICalendarService` is wrapped by
`Humans.Calendar.Services.CachingCalendarService` (Singleton decorator
inheriting `TrackedCache<Guid, CalendarEventInfo>`, warmed on startup).
The decorator exposes `ICalendarQueries` and is its only implementation.
The team read passes its event snapshot to the inner, which expands it;
detail reads project the cached row. Writes delegate to the inner service then
refresh the affected event row. `CalendarRepository` does not join the `Teams`
table — the inner stitches team names through `ITeamService`.

### CalendarService (Scoped — wrapped by CachingCalendarService Singleton decorator)

Repository: `ICalendarRepository`.

| Table | R/W |
|-------|-----|
| CalendarEvents | R/W |
| CalendarEventExceptions | R/W |

Cross-section calls use `IAuditLogService`, `ITeamService` (owner validation, live
display names, who coordinates a team) and `ISystemRoleService` (Board and Admin may
make any event public).

### CachingCalendarService (Singleton, `Humans.Calendar.Services`)

| Cache | Type | Read | Write | Invalidate |
|-------|------|------|-------|------------|
| `TrackedCache<Guid, CalendarEventInfo>` (`Calendar.Event`, warmed on startup) | Per-Entity | yes | yes | yes (per-event `ReplaceAsync` after each delegated write; whole-cache `Clear` when a write fails or is refused) |

Implements `ICalendarService`, `ICalendarQueries`. Resolves only the keyed
Scoped inner per call. The decorator never resolves Teams or contributors.
Surfaced on `/Debug/CacheStats`.

---


## ICalFeed

Folder: `src/Sections/Humans.Calendar/Services/`, with `ICalendarFeedContributor`,
`CalendarFeedItem` and `IICalFeedService` under `Humans.Calendar/Contracts/`
(the feed is Calendar-owned, not a section of its own). Puts My calendar
together for the page, the phone feed, the `my_calendar` MCP tool and the admin widget. Owns no
DB tables; joins the member's calendar events with what the
`ICalendarFeedContributor` implementations of other sections hand over. The feed requires a valid token in this section's own `CalendarFeedTokens`
table, reached through the internal `ICalendarFeedTokenService`.

### ICalFeedService (Scoped)

No repository. Injects `ICalendarFeedTokenService` (token validation),
`IUserService` (the user guard — a missing or merged user is a 404 before
the token is ever compared), `ICalendarQueries` (the cached events),
`CalendarFavouriteService`, `ITeamService` (the member's teams),
`IEnumerable<ICalendarFeedContributor>` and
`IOptions<EmailSettings>` (the base URL for links).

| Table | R/W |
|-------|-----|
| _(none — token check via `ICalendarFeedTokenService`, no direct DB access)_ | — |

### CalendarFavouriteService (Scoped, `Humans.Calendar.Services`)

Repository: `ICalendarRepository`. The caller's favourites, and their GDPR export (`CalendarFavourites`),
erasure and account merge.

| Table | R/W |
|-------|-----|
| CalendarEventFavourites | R/W |
| CalendarEvents | R |

### CalendarFeedTokenService (Scoped, `Humans.Calendar.Services`)

Repository: `ICalendarRepository`. `EnsureAsync` is a single
`GetOrAddFeedTokenAsync` round trip rather than a read then a write, so a racing
create loses on the primary key and adopts the winner's token instead of
500ing; the repository reports whether this call created the token. `RotateAsync` keeps the plain upsert, where last write wins. Both successful mutations audit the member as actor without exposing the credential; reads and adopted tokens do not audit. The service is Scoped to consume `IAuditLogService`. Internal:
the token's whole lifecycle stays inside the section. The internal admin widget reads token
presence through this service and exposes only a bool to its view, never the token.

| Table | R/W |
|-------|-----|
| CalendarFeedTokens | R/W |
| CalendarEvents | R |
| CalendarEventExceptions | R |

Also the section's `IUserDataContributor` (GDPR export slices
`CalendarFeedToken` — feed existence only, never the secret — and
`CalendarEventsCreated` — entries and occurrence edits the person's identity
chain created, soft-deleted included, read from both event tables — plus the
erasure path) and its `IUserMerge` (deletes the eliminated account's row; the survivor
keeps their own token and the dead account's feed URL stops working).

Each `ICalendarFeedContributor` is registered by the section that owns the dates, in that section's own `Section.cs`.

The fan-out is sequential for consistency with the other contributor
orchestrators, though separate contexts would make parallel safe.

---

