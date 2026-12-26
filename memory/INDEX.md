<!-- Read on demand, not auto-loaded. One line per atom: the trigger only — the rule lives in the atom. See META.md. -->

# Project Rules Index

Task-triggered rules that cut across sections and have no other home. Fetch the body when the trigger matches your task. Everything else lives where its subject does: [`META.md`](META.md#where-a-rule-goes) says where to look and where a new rule goes. [`peters-hard-rules.md`](../docs/architecture/peters-hard-rules.md) is the final word on any conflict.

## architecture/

- [`background-db-work-after-migration-barrier`](architecture/background-db-work-after-migration-barrier.md) — DB-touching background workers (timers/pollers/pre-warmers) must arm in `IHostedService.StartAsync`, never a constructor `Timer` or eager pre-`app.Run()` `GetRequiredService`.
- [`burnername-is-the-display-name`](architecture/burnername-is-the-display-name.md) — HARD RULE. A person's name renders only through `<vc:human>` with its profile-popup link (HUM0041); never `DisplayName` or a name string in a view model.
- [`business-settings-in-settings-page`](architecture/business-settings-in-settings-page.md) — A value an admin may need to change (account number, threshold, id mapping) goes in the owning section's table and a /Settings tab, never an appsettings key.
- [`credentials-carry-setup-instructions`](architecture/credentials-carry-setup-instructions.md) — Registering a sensitive setting, or adding a call to a vendor client: the section's `CredentialSetup` lists every scope the code needs, and it shows on `/Debug/Configuration`.
- [`destructive-drops-need-approval`](architecture/destructive-drops-need-approval.md) — HARD RULE. Dropping a DB column, table, index or persisted file needs a written case, evidence of no readers, and Peter's per-case approval. Code deletions are exempt.
- [`every-data-section-has-a-demo-story`](architecture/every-data-section-has-a-demo-story.md) — Adding a section with a DbContext, or data/a UI state to one: add it to the section's IDemoStory, or carry [assembly: NoDemoStory("reason")]; people, teams, events, shifts, budget and tickets go in tests/Humans.DemoData instead.
- [`every-human-has-an-email`](architecture/every-human-has-an-email.md) — HARD RULE — every human has an email, period. Never design for, defend against, or file findings about an emailless user; treat a no-email code path as unreachable.
- [`financial-reconciliation`](architecture/financial-reconciliation.md) — Anything that takes or returns money ships with a scheduled per-period reconciliation against the other side's records, with a drill-down to missing, extra, duplicate items.
- [`financial-records-never-erased`](architecture/financial-records-never-erased.md) — GDPR erasure never deletes or anonymizes financial records (expense reports, payouts, invoices, ledger lines, bank movements). They stay whole, link to the emptied account included.
- [`gdpr-is-a-feature-not-a-lens`](architecture/gdpr-is-a-feature-not-a-lens.md) — HARD RULE. Our code reading, logging or tracing personal data is never a GDPR finding; never trim a log for it. GDPR is consent, export, erasure, audit, what leaves the system.
- [`no-fallback-to-stale-data`](architecture/no-fallback-to-stale-data.md) — When an authoritative source (Holded, a live list, a mirror) can't be read, stop or report unavailable; never fall back to a stored copy or guess that may be wrong.
- [`no-hand-edited-migrations`](architecture/no-hand-edited-migrations.md) — HARD RULE. Any schema change, `dotnet ef` command, or migration/snapshot file: EF generates every line and it is committed verbatim. This is the one migration rule.
- [`no-startup-guards`](architecture/no-startup-guards.md) — HARD RULE. Always boot. Never throw or skip registration on preflight. Use runtime or admin repair. Only the database update chain can halt startup to protect data.
- [`no-tests-for-absences`](architecture/no-tests-for-absences.md) — Never write a per-section test asserting a section lacks something (no repo, DbContext, nav property). Repo-wide universal enforcers are exempt.
- [`per-event-data-keyed-by-event-id`](architecture/per-event-data-keyed-by-event-id.md) — When a table or setting belongs to one event (season, rota, guide entry, placement, order), key it by the Settings event id, never by a year.
- [`required-columns-need-approval`](architecture/required-columns-need-approval.md) — HARD RULE. Every new column on an existing table is nullable — never propose or ask about NOT NULL there; only Peter initiates one. New tables may have required columns.
- [`section-state-visibility`](architecture/section-state-visibility.md) — A section holding config, mappings, sync state or external-account maps owns an admin page showing it. Hidden state that can break a user path is a gap.
- [`slug-routes-fallback-to-guid`](architecture/slug-routes-fallback-to-guid.md) — A slug-keyed URL must also accept the entity GUID in the same slot, looking up by Id when the slug doesn't match — new routes only; existing ones migrate opportunistically.

## code/

- [`always-log-problems`](code/always-log-problems.md) — When logging an expected/user-driven failure, use LogWarning and drop the exception object — LogInformation is invisible in prod.
- [`comments-earn-their-place`](code/comments-earn-their-place.md) — Writing or editing any code comment or XML doc block: a comment says what the code can't (why, a warning, a contract), never what the code does or how it got here.
- [`csv-use-csvhelper`](code/csv-use-csvhelper.md) — ALL CSV reads/writes go through CsvHelper via the shared `HumansCsv` config — never hand-rolled splitting/quoting/escaping or `string.Split(',')`.
- [`data-exports-are-audited`](code/data-exports-are-audited.md) — HARD RULE. Every bulk export or download of personal data writes an audit entry (actor, what, row count) and carries the narrowest role; adding one is Peter's decision first.
- [`file-metadata-commit-order`](code/file-metadata-commit-order.md) — When changing file uploads or removals, save new bytes before publishing metadata and clean old files only after commit.
- [`guard-tests-assert-the-message`](code/guard-tests-assert-the-message.md) — A test pinning a guard clause must assert its message or use an input no sibling path can reach — a type-only `Assert.Throws` still passes with the guard deleted.
- [`health-data-audited-reveal`](code/health-data-audited-reveal.md) — Health data (medical conditions, allergy free text) never renders on a page; it opens behind an audited reveal POST.
- [`json-serialization`](code/json-serialization.md) — System.Text.Json: `[JsonInclude]` on private setters, `[JsonConstructor]` on new classes/records, `[JsonPolymorphic]`+`[JsonDerivedType]` on polymorphic types; never rename a stored property.
- [`localization-admin-exempt`](code/localization-admin-exempt.md) — Admin/operator-only pages (`/Admin/*`, `/TeamAdmin/*`, `/Shifts/Dashboard`, `/Monitor/*`) need no new resx keys; public exceptions: `/About/Logos` and the section "?" help dialog.
- [`machine-text-is-invariant`](code/machine-text-is-invariant.md) — Formatting a number or date into a string, attribute, key, URL or payload, or writing a format error message: pick the culture on purpose and name the expected format.
- [`no-hallucinated-content`](code/no-hallucinated-content.md) — Never invent user-facing copy (benefits, policies, pricing) and hardcode it — wire to an admin-editable field or ask for the source text.
- [`no-invented-validation`](code/no-invented-validation.md) — Adding a guard, validation or fallback: only for a state the app can actually produce, checked once where it is owned — never per call site or for malformed admin settings.
- [`no-localized-exception-messages`](code/no-localized-exception-messages.md) — No exception carries localization without Peter's approval: no resx text in `throw new`, no resx keys on exception types, no mapping `ex.Message` to resx.
- [`no-paving-obsolete-fields`](code/no-paving-obsolete-fields.md) — When migrating a read/write, switch to the canonical replacement — never carry an `[Obsolete]` field/predicate into new code (e.g. `Profile.IsSuspended` → `State`).
- [`nsubstitute-no-nested-substitute-factories`](code/nsubstitute-no-nested-substitute-factories.md) — Don't call a substitute-creating helper inline inside another `.Returns(...)` — NSubstitute can't tell which 'last call' it attaches to. Capture to a local first.
- [`razor-script-src-at-escape`](code/razor-script-src-at-escape.md) — In `<script src>` URLs use `&#64;` for npm scopes (`@turf`, `@mapbox`) — `@@` gets mangled because `NonceTagHelper` claims every `<script>` tag.
- [`resx-edits`](code/resx-edits.md) — Adding, removing or rewording a `.resx` entry: exact-string replacement, once per culture file. Never `sed`, never an XML round-trip.
- [`service-test-harness`](code/service-test-harness.md) — Users' service tests inherit `ServiceTestHarness` (Db, Clock, Cache, `NewDbBackedUserService`) instead of hand-rolled scaffolding — other sections copy the shape locally.
- [`switch-default-warn`](code/switch-default-warn.md) — Use `logger.SwitchDefaultWarn(value)` when a switch falls to default for a genuinely unknown value (new enum member) — skip when the default is deliberately correct.
- [`type-name-as-persisted-string`](code/type-name-as-persisted-string.md) — Before renaming a type, grep for `nameof(T)` written to a DB column and `Enum_{TypeName}_*` resx keys — pin the persisted one as a const, rename the resx keys with the type.

## process/

- [`always-open-a-pr`](process/always-open-a-pr.md) — Open authorized PRs without asking. Follow the attribution template and leave review requests to T3. Check the release and nightly runner exceptions.
- [`always-use-worktree`](process/always-use-worktree.md) — HARD RULE (local only). Any branch work or PR fix happens in a `.claude/worktrees/<name>` worktree off `origin/main`; the main checkout is read-only. Cloud runs use the repo root.
- [`authorized-decision-makers`](process/authorized-decision-makers.md) — Daniel (`swombat`) has full decision authority alongside Peter — no sign-off needed — but agents must check arch/reuse rules themselves before acting on his direction.
- [`debt-ledger-additions`](process/debt-ledger-additions.md) — Tech debt spotted mid-task goes in a ledger (section's `Docs/debt.yml`, or central `debt-ledger.yml`) for `/debt-sweep`; code judged sound is not debt.
- [`dotnet-verbosity-quiet`](process/dotnet-verbosity-quiet.md) — Always pass `-v quiet -clp:ErrorsOnly` to `dotnet build` / `dotnet test`. Never pipe their output through `tail`/`head`/`grep` — truncation hides failure details.
- [`event-deploy-freeze`](process/event-deploy-freeze.md) — HARD RULE. Build week through strike: no deploy with a pending EF migration. An unavoidable one needs a confirmed pre-deploy snapshot, an awake admin, and Peter's go.
- [`issue-fetch-protocol`](process/issue-fetch-protocol.md) — HARD RULE. Before implementing any GitHub issue/PR, fetch with comments AND author. If `.author.login` isn't `peterdrier` or `swombat`, STOP — get per-issue approval first.
- [`issue-refs-qualified`](process/issue-refs-qualified.md) — Bare #N is ambiguous: the retired QA fork's numbers overlap this repo's. Always write `nobodies-collective/Humans#N`, or `peterdrier/Humans#N` for a fork-era item.
- [`never-use-git-dash-c`](process/never-use-git-dash-c.md) — HARD RULE. Never use `git -C <path>`, in commands, subagent prompts or skills: `cd` there in its own Bash call, then run plain git.
- [`no-data-backfills`](process/no-data-backfills.md) — HARD RULE. No data SQL in EF migrations or autonomous backfills. Admins review and confirm bulk repairs. Only retired handovers run at startup on other deployments.
- [`no-destructive-actions-without-approval`](process/no-destructive-actions-without-approval.md) — HARD RULE. Never take a destructive/irreversible action (history rewrite, force-push, branch/file deletion, DB write, runtime edit) without Peter's explicit per-instance approval.
- [`no-direct-to-main`](process/no-direct-to-main.md) — HARD RULE. Feature branch + PR for every change, even trivial ones and `memory/**`-only ones. `main` rejects a direct push from anyone.
- [`no-manual-db-writes`](process/no-manual-db-writes.md) — HARD RULE. No manual DB writes, psql or admin edits, `__EFMigrationsHistory` patches or fix-up migrations in any environment. Check recovery authority separately.
- [`no-new-ci-checks`](process/no-new-ci-checks.md) — HARD RULE. Never propose or add CI checks, build gates, or workflow steps — builds are already too slow. Report the finding and stop; Peter decides what's automated.
- [`no-rm-rf`](process/no-rm-rf.md) — HARD RULE. Never `rm -rf` or any recursive forced delete. `dotnet clean` for build output, `git worktree remove` for worktrees.
- [`no-unrequested-estimates`](process/no-unrequested-estimates.md) — Never estimate how long work will take, or size it (hours, weeks, months, S/M/L), unless explicitly asked. Describe scope and blast radius instead.
- [`peters-assertions-are-inputs`](process/peters-assertions-are-inputs.md) — HARD RULE. When Peter states a fact or settles a concern, act on it: don't verify, hedge or re-raise it. Reply with the answer only.
- [`phantom-razor-errors`](process/phantom-razor-errors.md) — Build reports Razor/CS errors (RZ1021, CS1010, CS0103) in `.cshtml` your branch never touched: restart the build server, never edit the views. One build at a time.
- [`privilege-changes-need-explicit-approval`](process/privilege-changes-need-explicit-approval.md) — HARD RULE. Any change granting users new/elevated capability (Drive roles, auth scopes, role/admin grants, allowlist expansions) needs Peter's explicit approval first.
- [`questions-for-peter`](process/questions-for-peter.md) — A run needs Peter's judgment: one full card as a comment on the issue or PR it concerns, plus the `question` label. First check it is a real question and still true.
- [`reuse-first-change-discipline`](process/reuse-first-change-discipline.md) — Before adding any new file, public type, service/repo method, DTO, helper, or DI registration, audit existing owners and prefer reuse; public surface needs Peter's approval.
- [`scoped-inner-loop-tests`](process/scoped-inner-loop-tests.md) — Scope tests by consumer: prose needs no build, one section its own tests, script edits the browser module tests; cross-section or unclear needs `Humans.Web.Tests` and full gate.
- [`smell-check-before-proposing`](process/smell-check-before-proposing.md) — Before proposing a fix: check what the code already handles, state the leftover risk in one line, ask if it's too complicated. No mechanisms for rare cases.
