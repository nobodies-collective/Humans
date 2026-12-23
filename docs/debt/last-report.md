# Debt sweep — 2026-12-23

Ledger: 10 → 1 open row. Closed CAL-9, CAL-10, CAL-11, CAL-12, CAL-13, CAL-14, CAL-15, CAL-16, CAL-17; added none.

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
Hygiene: CAL-15 (D6 missing-coverage inventory), CAL-16 (stale comments). Substantive fixes: 12. One rung-14 commit; rounds 9, 11 and 12 record three rejected batches.

Deferred: CENTRAL-114 retains Peter's January retirement condition;
TicketOrder and TicketCheckoutOrder still exist. All Calendar rows are closed; none of their distinct corrections split selector instances.

Discovery section: Backdoor (review complete; no confirmed defect).
Removal section: YoungAdult (full section pass complete; no further eligible removal).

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

## Round 7 — Calendar display assumptions and redundant tests

CAL-17: occurrence display now explicitly uses normalized dates for all-day
items, and instant conversion for timed items. Production creates all-day
occurrences with dates, including legacy rows normalized at ToInfo. Corrected
the two retained all-day display fixtures to that shape; removed the impossible
null-end case and redundant DST case (legacy/DST expansion remains covered).
Removed seven tests of NodaTime itself and the weaker duplicate merge/token
case; the stronger test with a matching token still enforces the merge rule.
Removed stale test class commentary and corrected the concurrent feed-creation
comment. No member-visible behavior or section invariant changed.

Discovery covered Calendar occurrence construction, date display, timezone
validation and feed-token tests. Retained actual timezone validation, timed
midnight/multiday behavior, date display rules and legacy conversion coverage.
CAL-16 concerns production documentation and was kept separate from this batch.

Hygiene: closed CAL-15 under D6 after checking its cited service/repository paths;
it inventories missing tests, not a production defect. No coverage work added.

Validation: 425 Calendar tests, ledger YAML parsing and diff checks passed.
Commit: `refactor(calendar): remove impossible display assumptions (CAL-17)`.

## Round 8 — Calendar comment hygiene

CAL-16: corrected all seven named XML comments: feed 404 versus 500 behavior,
form-level error naming, token-dependent subscription URL, fallback-zone uses,
feed items shared with the community calendar, exclusive window end and
first-error form resolution. All claims were checked against their implementations
and consumers before editing. The section ledger remains as an empty inbox.

This round is hygiene, excluded from the substantive count. No production
behavior, public signature or invariant changed. No candidates in the seven-comment
batch were deferred. CENTRAL-114 remains under Peter's retirement condition.

Validation: 425 Calendar tests passed, including XML documentation compilation.
YAML parsing and diff checks passed.
Commit: `docs(calendar): correct stale API comments (CAL-16)`.

Next substantive selection: rung 14. Current-head score was measured before this
comment-only batch; no score refactor was selected or attempted. Finance visibility
candidates inspected were active test seams and remain intact. Calendar's combined
feed method was inspected, but a useful change that meets the full score bar has
not been established. Through round 8, no rung-14 commits or reverted batches.

## Round 9 — Rejected Finance preflight extraction

Attempted rung-14 methodComplexity refactor of Service.BookOneTransferAsync:
extract transfer eligibility and creditor-binding validation into two private
methods. Read-only review accepted the behavior-preserving guard order, messages,
cancellation and payment/audit/reconciliation paths.

Reforge rejected the batch against exact parent e4f28645c: BookOneTransferAsync
fell from CC 64 / 127 points to CC 58 / 111 points, but the batch verdict was
regressed and implementationShape increased by 10 points. Surface delta was 0;
suspiciousImprovements was empty. The entire production change was reverted.
No Finance tests were run: measurement failed the bar before that gate.
Verified the Finance source exactly matches HEAD after the revert.

No substantive fix, contract change or ledger change this round. The report is
the only committed change. The largest hotspot has been investigated and rejected;
continue with other rung-14 candidates next round, without retrying this extraction.
Commit: `docs(debt): record rejected Finance preflight extraction`.

## Round 10 — Explicit Shifts repository mutations

Score: mutationModeParameter — remove add/update mode dispatch from the repository.
Event settings and rotas now have explicit add/update operations. Shift insertion
reuses AddShiftsAsync; shift edits use UpdateShiftAsync. Removed EntityMutationMode
and switched every caller. Rota tag replacement remains a single save with fields:
null keeps tags, empty clears them, unknown ids are ignored. AddRotasAsync was not
used for single rota creation because it appends tags, whereas this path replaces
an existing supplied tag collection. The private replacement helper preserves that
behavior for both add and update.

The named rule entries for SaveEventSettingsAsync, SaveRotaAsync and SaveShiftAsync
were each 25 points in IShiftManagementRepository and 25 in ShiftRepository; all
six entries are removed (150 → 0). Shifts source was unchanged from the start
baseline through the exact parent; its parent score confirms 150 points for this
rule and the candidate score confirms none. Reforge measured 145 points removed
against parent 8eec53803: improved, surface delta 0, suspiciousImprovements empty.
This is the first rung-14 commit, within the six-batch and 408-point ceilings.

Worth making without scoring: repository callers state the intended persistence
operation and cannot select the wrong mode. Read-only review accepted the tag,
child-graph, save and caller semantics. All related mode saves were included;
no compatible candidate was split. No public contract, schema, user-facing behavior
or section invariant changed. Internal repository methods fall under D2.

Validation: 1,152 Shifts tests passed; no retired-mode/save references remain.
YAML and diff checks passed.
Commit: `refactor(shifts): make repository mutations explicit`.

## Round 11 — Rejected internal Shifts search contract

Attempted exportedUnusedExternally correction: move SearchAsync from public
IShiftService to existing internal IShiftManagement and make RotaSearchHit internal.
The section's own contributor was its only production caller and already exports
shared SearchHit values. GetRotaAsync was excluded because the public Razor view
component's public constructor needs IShiftService; its own-reader requirement
cannot be moved to an internal interface there without changing discovery or
hiding a dependency. No other compatible public search member was found.

Reforge against exact parent a094f57a4 reported improved with 7 points removed
(surface -7, implementationShape 0), below the 10-point bar. The named unused
SearchAsync entry fell 2 → 0, but suspiciousImprovements contained a
canonical-consolidation advisory. The entire batch was reverted for both failures.
No tests were run after the failed measurement gate; Shifts source and tests were
verified identical to HEAD. No substantive fix or contract change remains.

The ProfileEmailsController write-capable-interface candidate was also excluded:
its shared EmailsViewModelBuilder actually requires IUserManagement reads that
IUserService does not expose. Narrowing only the controller would hide that need.

Validation: exact source reversion, YAML parsing and report diff check.
Commit: `docs(debt): record rejected Shifts search narrowing`.

## Round 12 — Rejected unused Auth role query removal

Attempted exportedUnusedExternally removal of HasAnyActiveAssignmentAsync from
ISystemRoleService, CachingSystemRoleService, SystemRoleService,
ISystemRoleRepository and SystemRoleRepository, with its two cache-test assertions
and technical references. Exact-name source search found no production caller.
The related GetUserIdsWithActiveAssignmentsAsync was excluded because Consent
uses it. Read-only review accepted the deletion; no authorization, audit, retention
or role-assignment behavior changed.

Against exact parent c49425b6e, reforge measured 15 points removed: improved,
surface -6, implementationShape -9. HasAnyActiveAssignmentAsync's named
exportedUnusedExternally entry fell 2 → 0 (and exportedReadMethod 4 → 0), but
suspiciousImprovements contained a canonical-consolidation advisory. The batch
therefore failed the explicit empty-suspicion gate and was fully reverted.

Verified Auth source, tests and docs identical to HEAD. No tests were run after
the failed measurement gate. No production change, contract removal or substantive
fix remains this round. Do not retry this API deletion under rung 14 tonight.

Validation: exact source reversion, YAML parsing and report diff check.
Commit: `docs(debt): record rejected Auth query removal`.

## Round 13 — Agent shift-view ownership

Removed AgentUserContextProvider's redundant active-event lookup and its Settings
constructor dependency. IShiftView already guarantees an empty summary without
an active event, and its implementation owns filtering signups to that event.
The provider now consumes that existing contract directly. Removed the obsolete
Settings mock from its fixture; the existing no-event and upcoming-shift tests
remain. Production plus tests remove nine lines overall.

Discovery covered both Agent shift-view consumers. AgentToolDispatcher retains
its Settings check because it returns a distinct no-active-event error; changing
that would change behavior and is outside this deletion batch. No public contract,
schema, authorization or member-visible invariant changed.

Rung 14 is drained for tonight after at least ten unworkable candidates: the ten
FinanceOverviewService helpers inspected are active test seams (IsStripeGateway,
StripeSources, BuildLedgerCards, VatDue, IrpfDue, TaxFiling, BuildOwed,
BuildSepaInProgress, BuildWork, BuildBudget); Governance's inspected helpers likewise
have direct tests. Preserve those seams. The three rejected score batches remain
reverted. No nightly score total or target result is asserted here.

Rung 12: last night's Discovery section was Auth, so tonight's is Backdoor.
Reviewed member flows, data lifecycle and views; a read-only helper reviewed read
API controllers, OAuth stores, MCP wiring, filters and section registration. No
confirmed current defect found. Flash-string hits checked were operator-only,
the display-sort baseline is empty, and Calendar/Tickets TODO/HACK search was empty.
Name-only and standalone coverage work were not selected.

Validation: 238 Agent tests passed. Contract/constructor consumer checks, YAML
and diff checks passed. No tests added; no score gate applies to this rung-13 fix.
Commit: `refactor(agent): rely on the shift view for active events`.

## Round 14 — Empty Google Drive Activity stub

Replaced the unconfigured activity stub's no-await async iterator with .NET 10's
AsyncEnumerable.Empty<DriveActivityEvent>(). Removed its CS1998 suppression,
EnumeratorCancellation attribute and unused diagnostic logger constructor. The
adapter remains unconfigured and returns no activity; production Monitor skips
unconfigured clients without advancing its marker. Source removes seven lines
net; no new tests or public contract changes.

Discovery found one matching async stub/suppression in Google. The real activity
client performs I/O and stays unchanged. Caller checks include Section's DI,
Monitor and its existing unconfigured-marker test. Read-only review accepted.
The constructor has no direct source or test callers. No member-visible behavior,
schema, authorization or section invariant changed.

Removal checks since Agent covered Audit's live readers and permanent exception,
Auth's retained reads (without retrying rejected API removal), Backdoor and BoxOffice,
Budget, and a call/suppression census through the intervening sections. Campaigns
service/repository methods are live; apparent zero-call hits such as HeaderName,
FormatRow and ClearAll are method-group callbacks, and SeedFolder is a live test
seam. No Cron compatibility shim was found. This is not a claim that every section
or rung is drained.

Validation: 802 Google tests and 28 Monitor tests passed. YAML and diff checks
passed. No score gate applies to this rung-13 removal.
Commit: `refactor(google): use an empty sequence for stub activity`.


## Round 15 — One department management access helper

Removed ShiftAdminController.ResolveDepartmentApprovalAsync, whose body exactly
matched ResolveDepartmentManagementAsync. All ten approval, bail, assignment and
volunteer-search callers now use the retained helper. Every action still resolves
the URL's department and requires Shifts.Manage on that team; this is the shared
rule already stated in Shifts-1. No authorization check was removed or widened.
Production removes five lines net, with no test changes.

Discovery compared expression helpers throughout Shifts and checked the shared
Teams base implementation and every changed caller. The index's read-access
callback and the signup/shift/rota ownership probes serve different rules and
remain intact. No compatible duplicate wrapper was split. No public contract,
schema, strings, layout or member-visible behavior changed; Shifts' invariant
remains accurate. Other identical expressions found across sections represent
separate permissions or local formatting, so they were not combined into a new
cross-section helper.

Additional Finds checks found no TODO/HACK in source and no removable non-generated
suppression beyond the already-fixed Google stub. Checked print views are
operator-only, and Tour explicitly requires English. These are exclusions, not
fixes or a claim that the remaining removal pass is drained.

Validation: 1,152 Shifts tests passed. Exact parent-body comparison, no retired
helper references, ledger YAML parsing and diff checks passed. No score gate
applies to this rung-13 removal.
Commit: `refactor(shifts): reuse department management access`.


## Round 16 — Remove unused all-day aliases

Removed ShiftManagementService.AllDayShiftStartTime and AllDayShiftEndTime. They
were unused forwarding properties over Shift.AllDayWindowStart/End. Domain time
resolution, user summaries and existing tests already use Shift directly; the
08:00–18:00 all-day window remains there. Production removes four lines net.
No test, contract, schema, string or invariant change is needed.

Discovery counted private/internal field and property names throughout sections,
then searched all tracked source, Razor, tests and docs for both aliases. These
were the only unused member candidates from that pass. Both are included; no
compatible alias was split. They were discovered after round 15's duplicate-method
batch had been frozen, so that earlier commit did not exclude a known candidate.
Reflection-discovered DbContext factories, controller/attribute types and live
extension classes found by the type census were retained.

Rung 11 triage: the 100-issue query returned only nobodies-collective/Humans#1434,
Peter's demo-state inventory, with no comments and no open-PR reference. Existing
Users, Campaigns and Issues stories already cover portions. Missing Preapprovals
and Workgroups stories remain separate demo work; no issue was closed or changed.
In particular, Preapprovals creation requires a real resolvable Holded account and
the caller context, so a safe story needs its prerequisites planned first.

Validation: full solution build passed for the unused-code diagnostic census;
no IDE0051, IDE0052, CS0169 or CS0414 finding. 1,152 Shifts tests passed against
the completed alias removal. No alias references remain; YAML and diff checks
passed. No score gate applies to this rung-13 removal.
Commit: `refactor(shifts): remove unused all-day aliases`.


## Round 17 — Stop audit

No production change this round. The inbox remains 10 → 1 for the run, with only
CENTRAL-114 deferred by Peter's TicketTailor retirement condition. No new row or
contract proposal was added. Substantive fixes remain 12; this report-only commit
is hygiene.

The configured Finds produced no further eligible batch:

- No root cluster, actionable dead/duplicate inbox row, display-sort baseline
  entry or Calendar/Tickets TODO/HACK remains. The full source TODO/HACK pass was
  empty too.
- Checked flash/view string hits are operator-only, explicit English test/marketing
  surfaces or non-rendered imports. Existing resource-key exceptions were retained;
  standalone naming changes do not meet the substantive-fix bar.
- The cancellation pass retained committed-write completion, sync checkpoints,
  timeout reporting and cache/startup behavior. No remaining read-only production
  cancellation simplification was verified. Standalone name/coverage work was not
  substituted for production debt.
- Rung 11 is triage only. Its reviewed issue set (limit 100) contains nobodies-collective/Humans#1434's demo
  inventory, already partly implemented. No issue was closed; missing stories
  retain their accounting/caller prerequisites described in round 16.
- Backdoor's discovery review is complete. Rung 14 stopped after ten unworkable
  candidates and its three rejected batches remain reverted.
- The removal pass reached YoungAdult. Whole-source method/type/member censuses,
  duplicate-body comparisons, caller checks and the compiler diagnostic census
  found no further eligible deletion. Framework overrides, reflection-discovered
  DbContext factories, controller/attribute types, live extension methods and
  domain/test seams stay. The final zero-call method-chain results were framework
  authorization overrides and OAuth store interface members, not dead APIs.

Optional ReSharper inspection was stopped after repeated SDK assembly-loading
errors (System.Composition.AttributedModel and Microsoft.Bcl.AsyncInterfaces
10.0.0.1); it produced no usable SARIF report. Its log is outside the checkout at
/home/drierp/.humans-debt-runner/logs/inspect-2026-12-23.log. No tool or analyzer
configuration was changed, and the resharper-warnings theme was neither retired
nor marked zero. The required rung-13 compiler/suppression/caller checks were
completed independently; this optional diagnostic was not used as drain evidence.
The inspection and its child processes have ended.

Validation: report claims checked against source and recorded results, YAML parsing
and diff checks passed. The full solution build passed in round 16; the latest
production change passed all 1,152 Shifts tests. The wrapper owns the final full
build/non-integration gate and publication. No integration tests, push or PR writes.

Discovery section: Backdoor (review complete; no confirmed defect).
Removal section: YoungAdult (full section pass complete).

Time used at the stop audit: 1h 20m 38s.

Stop: ledger drained
