# Debt sweep — 2026-12-23

Ledger: 10 → 4 open rows. Closed CAL-9, CAL-10, CAL-11, CAL-12, CAL-13, CAL-14; added none.

## Round 1 — Calendar owner selection

CAL-9: the shared create/edit selector now retains an unavailable owner as a
selected option, using the existing translated instruction to choose an active
team. Editing an unrelated field no longer silently assigns the first eligible
team. Existing service validation still refuses inactive or hidden owners.
The section invariant now describes the required explicit choice.

Discovery covered the selector, its create/edit consumers, and validation
redisplays. No compatible sibling correction was excluded or split.
A rendered Razor regression failed before the production fix and covers eligible
and unavailable owners, including submitted ModelState. Read-only review accepted.

Validation: Calendar tests, ledger YAML parsing, diff and suppression checks.
Commit: `fix(calendar): preserve unavailable event owners (CAL-9)`.

Pre-approved contract changes: none.
Needs Peter: none newly identified.
Hygiene: none. Substantive fixes: 6. No rung-14 work or reverts.

Deferred: CENTRAL-114 retains Peter's January retirement condition;
TicketOrder and TicketCheckoutOrder still exist. Remaining Calendar rows await
later rounds; they are distinct corrections, not split selector instances.

Discovery section: not reached (ledger work).
Removal section: not reached (ledger work).

## Round 2 — Clear occurrence overrides

CAL-10: clearing all override fields removes the occurrence exception instead of
rejecting the save. Timed and all-day occurrences return to the series values;
a previously cancelled occurrence is restored too. An initially blank submission
creates no exception. The internal repository no longer returns an obsolete
validation result; no public contract or schema changed.

The shared mutation path covers all override fields and legacy identity lookup.
Cancellation still retains non-empty overrides. Audit and cache refresh remain
on the successful service path. No same-correction candidates were split;
CAL-11 through CAL-17 describe distinct work for subsequent rounds.

Validation: all four regression cases failed before the production change;
439 Calendar tests passed after it, including existing audit/cache tests.
Ledger YAML parsing and diff checks passed; read-only review accepted.
Updated the invariant and health document's removed validator reference.
Commit: `fix(calendar): restore occurrences after clearing overrides (CAL-10)`.

## Round 3 — Upcoming personal calendar series

CAL-11: my_calendar now includes a recurring series only when Calendar's existing
recurrence helper finds an occurrence overlapping the requested window. Ended
COUNT/UNTIL series, future series and sparse series with no occurrence in the
window are excluded; overlapping ongoing occurrences remain. Each qualifying
series still appears once with its original rule and time zone.

Discovery covered Calendar's recurrence checks, Workgroups' contributor and all
feed-item consumers. The community calendar already expands to its window;
subscription feeds and the admin feed inventory intentionally show whole series.
Scanner reads only Shifts items. No compatible sibling correction was excluded.
Remaining ledger rows concern distinct corrections for later rounds.

Validation: the updated MCP regression failed before the production fix;
439 Calendar tests passed after it. Ledger YAML parsing and diff checks passed.
No public contract, schema, localization or authorization change.
Commit: `fix(calendar): filter personal series by upcoming occurrences (CAL-11)`.

## Round 4 — Audit failure ownership

CAL-12: removed Calendar's unreachable audit-persistence catch and critical-log
branch. Audit owns best-effort persistence and logs failures before returning;
Calendar retains all four event/occurrence audit calls and the target metadata.
Removed four tests whose mocks violated that contract and their assertion helper.
Existing Calendar audit/cache tests and Audit failure-detail tests retain the rules.

Discovery covered every Calendar audit caller; feed-token writes already delegate
directly. No related candidate was split. No member-visible behavior, public
contract or schema changed; Calendar's invariant remains true. Its health document
now describes Audit as the failure-handling owner.

Validation: 435 Calendar tests and 89 Audit tests passed. YAML and diff checks
also passed. Read-only review accepted. No new tests added.
Commit: `refactor(calendar): delegate audit failures to Audit (CAL-12)`.

## Round 5 — All-day date ownership

CAL-13: the event edit form now consumes the dates normalized by ToInfo rather
than repeating legacy-instant fallback logic. Occurrence editing, event rendering
and CalendarOccurrence.EndLocalDate reuse CalendarService.AllDayInclusiveEndDate.
No new helper or contract was introduced; production behavior and the section's
invariants remain unchanged.

Discovery covered date fallback and previous-day conversions throughout Calendar,
plus shared form consumers. The recurrence expander's previous-day operation
bounds RRULE evaluation, so it is not an event-display conversion and was excluded.
No compatible display conversion was split. CAL-14's occurrence identity rule is
a different correction for a later round.

Validation: 435 Calendar tests passed, including date round trips, legacy
expansion, occurrence display and edit forms. YAML parsing and diff checks passed.
No new tests, strings, authorization, schema or rendered layout changes.
Commit: `refactor(calendar): reuse all-day date normalization (CAL-13)`.

## Round 6 — Occurrence exception identity

CAL-14: CalendarEventInfo.FindException now owns choosing a date identity for
all-day events or an instant identity for timed events. The occurrence edit form,
existing-exception mutation check and expansion all use that same lookup.
The method is internal (D2); no public contract or behavior changed.

Discovery covered every date/instant identity comparison in Calendar. The
repository lookup also handles legacy persisted identities, and the remaining
service comparison checks generated occurrences rather than exception rows;
those different semantics were excluded. No compatible lookup was split.
Existing section invariants remain accurate.

Validation: 435 Calendar tests, ledger YAML parsing and diff checks passed.
Existing tests exercise timed/all-day edit forms, changed recurrence identities,
cancellation and override expansion. No test or schema additions.
Commit: `refactor(calendar): share occurrence exception lookup (CAL-14)`.
