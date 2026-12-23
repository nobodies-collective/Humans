<!-- freshness:triggers
  src/Sections/Humans.Calendar/**
  tests/Humans.Calendar.Tests/**
  docs/guide/Calendar.md
  src/Sections/Humans.Audit/Services/AuditLogService.cs
-->

# Calendar — Target Shape

Regenerated every section-doctor run, before any scan. Not a description of today's code:
the shape the section's behavior implies. History rows at the bottom.

## 1. What the section does

Two things that share a roof and no data path.

**A community calendar.** Anyone signed in can see what is happening across the organisation:
this month as a grid or a list, one team's month, or an agenda of what is coming up, in a
display zone they pick on the page. Most of it is entries people put there. An entry belongs to
a team, is a one-off or a repeating series, and one date of a series can be moved, retitled or
dropped without disturbing the rest. An entry covers whole days or runs between two clock times,
and the two are stored differently. The rest belongs to other parts of the system, which hand
over things already on their own schedules; those appear beside the calendar's own entries,
labelled with where they came from and linking back there. Anyone signed in can change anything
the calendar owns, for any team. Deleting hides an entry and keeps it in the record.

**A personal subscription feed.** Each person can create a secret address that any calendar app
can subscribe to. It lists the dated commitments they have elsewhere in the system and carries
no calendar entries. They can replace the address, which kills every copy handed out before.
UsersAdmin, Board and Admin can see the same list on a person's record and whether an address
exists, never the address. A person's own AI assistant can ask for the list too.

The calendar also lends out its event form and its understanding of repeat rules, so an entry
kept by another part of the system repeats exactly as one kept here.

## 2. The shapes

Every externally reachable thing, grouped by the question it answers.

| Question-shape | Surfaces answering it | Notes |
|---|---|---|
| *What is scheduled between these two instants (optionally for one team)?* | `/Calendar`, `/Calendar/List`, `/Calendar/Agenda`, `/Calendar/Team/{teamId}`; `ICalendarQueries.GetOccurrencesInWindowAsync` | They differ in how the window is derived and how it is rendered. Nothing else. |
| *What is this one entry?* | `/Calendar/Event/{id}`; `ICalendarQueries.GetEventInfoAsync` | The page, the forms and the window read share one cached snapshot. |
| *Change a whole entry* | `Event/Create`, `Event/{id}/Edit`, `Event/{id}/Delete`; `CreateEventWithResultAsync`, `UpdateEventWithResultAsync`, `DeleteEventAsync` on `ICalendarService` | Create and update share one input record. The overloads that take an actor serve the demo story only. |
| *Change one occurrence of a series* | `Event/{id}/Occurrence/{originalStartUtc}/Edit`, `.../Cancel`; `OverrideOccurrenceAsync`, `CancelOccurrenceAsync` | One upsert against the occurrence's identity with a different field-setter. |
| *What has this person committed to?* | `GET /api/ical/{userId}/{token}.ics`; `IICalFeedService.GetFeedItemsAsync` (Scanner's ticket card); `UserCalendarViewComponent`; the `my_calendar` MCP tool | Reads no Calendar table except the token check. |
| *What is my feed address, and replace it* | the card on `/Calendar`; `POST /Calendar/Ical/Create`; `POST /Calendar/Ical/Regenerate`; `ICalendarFeedTokenService` | Minted by the create button, never by a GET. |
| *What does Calendar hold about this person; erase it; fold it into another account* | `CalendarFeedTokenService` as `IUserDataContributor` and `IUserMerge` | Export covers the feed and the entries the person created; erasure and merge touch the token row only. |
| *Put my section's dates in the feeds, the community calendar, or both* | `ICalendarFeedContributor`, `CalendarFeedItem` | Implementers reference Calendar, never the reverse. |
| *Let my section's own items be edited and repeated the same way* | `ICalendarEventForm`, `CalendarEventForm`, `CalendarEventTimes`, `CalendarRecurrence`; the `_CalendarEventForm` and `_CalendarLocation` partials | UI and rules only. No calendar entry crosses the boundary. |

Everything else the section exposes — `Section`, `CalendarResource`, `ISectionNav`,
`ISectionChrome`, `IUserPart` — is framework discovery, not a question.

## 3. Structure

The layout those shapes imply, written fresh.

- **One window read.** Snapshot the cached entries, prefilter against the window, expand
  recurrence, merge the changed occurrences, add what contributors hand in. A route contributes a
  window and a view name; nothing else.
- **One silhouette per entry mutation**: validate → repository write → audit (best-effort, loud on
  failure) → refresh this entry's cache row. The per-occurrence pair is one upsert with a
  field-setter argument.
- **All-day and timed are one entry type with two storages**, and the boundary is one projection:
  everything above it sees dates for an all-day entry and instants for a timed one, whatever the
  row underneath holds.
- **Repeat rules are read in one place**, which every writer and every reader goes through,
  other sections included.
- **The repository is the only thing that names a `DbSet`.** Team names are stitched in memory
  from `ITeamService`, once.
- **The feed is a separate object with no repository**: check the token through the token service,
  fan out over contributors, sort, serialize.
- **The token is its own small service over its own table**, uncached, with the user-lifecycle
  fan-outs beside it.

## 4. Invariants

The rules a member would notice are in [Calendar.md](Calendar.md#invariants), by id. This is where
each is enforced; a change that removes the enforcement breaks the rule.

| Rule | Enforced by |
|---|---|
| Calendar-1 | `CalendarFeedTokenConfiguration.cs#Configure` (the member is the key) |
| Calendar-2 | `CalendarRepository.GetOrAddFeedTokenAsync` never replaces; `CalendarFeedTokenService.RotateAsync` does |
| Calendar-3 | `CalendarFeedTokenService.ContributeForUserAsync` exports a flag; `EnsureAsync` and `RotateAsync` audit fixed text |
| Calendar-4 | `CalendarFeedTokenService.EraseForUserAsync`, `CalendarFeedTokenService.ReassignAsync` |
| Calendar-5 | `CalendarFeedTokenService.ContributeForIdentityChainAsync` over `CalendarRepository.GetCreatedByAsync`, which looks past the delete filter |
| Calendar-6 | `CalendarFeedTokenService.ErasureDeclaration` |
| Calendar-7 | `CalendarService.CanOwnEvents`, asked by `RejectOwningTeamAsync` on create and update |
| Calendar-8 | `[BindRequired]` on `CalendarEventFormViewModel`; `CalendarEventForm.Resolve` |
| Calendar-9 | `CalendarEvent.Validate`; `CalendarRecurrenceRules.GetOverrideRefusal` |
| Calendar-10 | `CalendarOccurrenceExpander.ToInfo` hands out dates, never instants, for an all-day entry |
| Calendar-11 | `CalendarOccurrenceExpander.ExpandTimedOccurrences` expands in the series' own zone |
| Calendar-12 | `CalendarRecurrenceRules.IsDateOnlyRecurrence` |
| Calendar-13 | `CalendarRecurrenceRules.RecurrenceRuleRefusal` |
| Calendar-14 | the query filters in `CalendarEventConfiguration.cs#Configure` and `CalendarEventExceptionConfiguration.cs#Configure` |
| Calendar-15 | `CalendarService.IsOccurrenceIdentity` |
| Calendar-16 | `CalendarOccurrenceExpander.ApplyOverride` |
| Calendar-17, Calendar-18 | `CalendarService.UpdateEventWithResultAsync` |
| Calendar-19 | `CalendarOccurrenceExpander.ApplyExceptions` |

Rules a member would not see, but a change could break:

1. Anonymous callers reach exactly one endpoint, `ICalFeedApiController.GetFeed`; `CalendarController`
   carries `[Authorize]` at class level.
2. Every failure of the feed address is one null from `ICalFeedService.GetFeedIcsAsync`, which the
   controller maps to one bare 404. A user id resolved to another account counts as a failure.
3. The stored end of a series is a conservative bound, and `CalendarOccurrenceExpander.FilterForWindow`,
   the only prefilter, keeps every entry carrying a changed occurrence.
4. A timed entry sets the repeat rule and its zone together or not at all: `CalendarEvent.Validate`.
5. A failed audit write after an entry change never undoes or hides it. Audit logs the failure and
   does not throw; `CalendarService.LogCommittedMutationAsync` delegates that handling to Audit.
6. One exception row per occurrence identity: the unique indexes in
   `CalendarEventExceptionConfiguration.cs#Configure`. A row either cancels or overrides something;
   `CalendarRepository.UpsertExceptionAsync` removes it when `CalendarEventException.HasChanges` is false.
7. Every write leaves the cache agreeing with the database for that entry, and a write that fails
   drops the whole cache: `CachingCalendarService.MutateWithResultAsync`,
   `CachingCalendarService.MutateEventAsync`.
8. A contributor that throws costs the community calendar only its own items
   (`CalendarService.FanOutContributorItemsAsync`) and fails a personal feed whole
   (`ICalFeedService.GetFeedItemsAsync`).

## 5. Seams — specified, not built

- **Putting a changed occurrence back to the series.** The use case says clearing a field returns
  it to the series; clearing the last one is refused, and a cancelled occurrence
  appears only in the change history, so no page offers a way to undo either.
- **Calendar entries in the personal feed.** The halves share no data path; the cached projection
  could carry that traffic if they ever do.

## 6. Deliberately not done

- **Resource-based authorization on calendar entries.** Open by design; the audit log is the
  control. Not an unfinished gate.
- **An FK or nav from an entry to its team.** Cross-section constraints are not used; the
  in-memory stitch is the replacement.
- **A contracts leaf project.** A leaf exists only where a cycle forces one, and the contributor
  fan-out inverts the arrow.
- **A cache row per changed occurrence.** The parent entry is the eviction unit.
- **A cache, or any persistence, for contributed items or feed output.** The items belong to the
  sections that hand them over; the read asks every time.
- **A cache for feed tokens, or an index on the token.** The address carries the member's id, so
  the check is a lookup by member plus a compare.
- **A token derived from a server secret.** Addresses are handed to third parties and live for
  years, so one person's must be replaceable without breaking everyone's.
- **A parallel contributor fan-out.** It would be safe; sequential matches the other fan-outs.
- **An index on the all-day date columns, pagination, or expansion in SQL.** The only SQL read behind a
  window is load-everything, and the prefilter runs in memory.
- **Deleting calendar entries with their creator.** An entry is a team's schedule, not personal
  data.

## Load-bearing weirdness

Settled decisions. Later runs should stop re-litigating these. The traps in the code itself are
listed in [Calendar.md](Calendar.md#architecture).

- **`CalendarAuditSubjectTypes` are string literals, never `nameof`.** They are persisted values
  matched by equality against rows already stored.
- **All-day ends are stored exclusive and displayed inclusive.** The one-day subtraction in the
  edit form is the conversion back, not an off-by-one.
- **The old instant columns stay on all-day rows.** No backfill was run and none is owed: the read
  is the migration.
- **The two contributor fan-outs fail in opposite directions on purpose.** A short personal feed
  would silently lose someone's commitments; a broken contributor must not take down everyone's
  calendar.
- **`ICalendarQueries` is not part of `ICalendarService`.** The keyed inner could only implement
  the window read with code nothing can reach.
- **The token mint catches the primary-key collision instead of locking.** Two creates can race;
  the loser returns the winner's token.
- **`CalendarResource` is public** because `CalendarEventForm.Resolve` takes its localizer from
  other sections, and the boot localization diagnostic finds markers among exported types.

## History

| Run | Date | Headline | PR |
|---|---|---|---|
| 1 | 2026-09-01 | List view rendered all-day and multi-day events wrong; documented-but-unpinned invariants given tests; false crefs and a phantom `OwningTeam` nav cut | peterdrier/Humans#1578 |
| 2 | 2026-09-19 | Workgroups' contributor named everywhere the set was enumerated as Shifts + Events only; comments describing code that is not there corrected; resolved debt rows and dead prose cut | peterdrier/Humans#1744 |
| 3 | 2026-10-04 | Guide said editing a series changes only future occurrences and never mentioned the personal feed; target gained the feed-token half; the audit-failure LogCritical pinned | peterdrier/Humans#1898 |
| 4 | 2026-12-22 | Guide promised a team filter and an optional end time that no page has; the feed card left out meetings; saving an edit can move an event off an inactive team (queued) | nobodies-collective/Humans#1483 |
