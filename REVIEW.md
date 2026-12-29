# Code review

Catch consequential defects while concentrating human attention where judgment matters. A person owns every shipped change: Peter.

Apply the repository rules in [AGENTS.md](AGENTS.md), [Peter's hard rules](docs/architecture/peters-hard-rules.md), the reject list in [code-review-rules.md](docs/architecture/code-review-rules.md), any atom in [memory/INDEX.md](memory/INDEX.md) whose trigger matches the change, and the touched section's `Docs/<Section>.md`. This policy adapts [How the Claude Code team does code review](https://claude.dev/blog/solving-code-review-at-anthropic/).

## Hard rules

No reviewer, author or agent may waive these. A PR that breaks one is blocked, whatever its size or tier.

1. **Migrations are never edited by hand.** Only `dotnet ef migrations add` writes migration files. Never edit, delete, rename or regenerate a migration that has merged to `main` (QA has applied it; QA is never reset from prod). A wrong merged migration is fixed by a new EF-generated migration on top. ([`no-hand-edited-migrations`](memory/architecture/no-hand-edited-migrations.md))
2. **Every new column on an existing table is nullable.** Code treats null as "unanswered" or "not set". Add a required column only when Peter asked for that column himself, linked in the PR — never propose or ask for one. Completely new tables can have required columns from the start. ([`required-columns-need-approval`](memory/architecture/required-columns-need-approval.md))

Run the [`ef-migration-reviewer`](.claude/agents/ef-migration-reviewer.md) before committing a migration. Regenerate and re-review to clear all CRITICAL findings.

## 1. Establish intent and risk first

Understand the intended behavior, the sections and boundaries it touches, and plausible failures. Select the tier from the actual change:

| Tier | Scope |
|---|---|
| `tier:lightweight` | Docs, copy and changes without behavioral effects |
| `tier:standard` | Ordinary product behavior inside one section |
| `tier:thorough` | Authorization, personal data or GDPR paths, schema or migrations, Cron jobs, money (Finance, Budget, Expenses, Holded, Tickets), cross-section contracts, analyzers, CI or deployment |

Use the highest applicable tier. A small diff can carry substantial risk. The PR states its tier.

## 2. Verify before requesting review

Run the applicable checks from `AGENTS.md` (build, the section's tests, `dotnet format whitespace --verify-no-changes`) and give the results in the PR. Exercise the changed behavior; for new or changed views, run the `screen-review` skill on local demo data. Its look verdict comes first: a screen judged ugly is redrawn, not patched, and only then checked against `docs/design/screen-rules.md`. At most six screenshots on a PR, each of something it changed; never from QA, a preview or production: they show real people (R91). Explain meaningful gaps.

## 3. Review with fresh context

Assess the issue, the diff and the surrounding code independently of the author's narrative. Check whether the change solves the underlying problem and fits the architecture: section data ownership, layers, and public surface. For new or reshaped `.cshtml` views, check against [`docs/design/DESIGN.md`](docs/design/DESIGN.md) and [`docs/design/screen-rules.md`](docs/design/screen-rules.md) (`read`-tagged rules on changed markup; leave untouched debt on older screens alone).

Check the words too. Every new or changed name, screen string, doc line and comment uses the settled term for its concept. Shared terms are in the root [`CONTEXT.md`](CONTEXT.md); each section's own terms are in `src/Sections/Humans.<Section>/Docs/CONTEXT.md`, listed under *Section glossaries* in the root file. A term listed under _Avoid_ is a finding: name the glossary entry and the word to use. A section with no glossary yet has nothing to check against.

## 4. Give security a distinct pass

In this repository, trace roles, policies and authorization handlers through controllers, view components, API endpoints, Cron jobs, exports and downloads, including the deny paths. Check personal data (profiles, contact details, IBANs, medical and dietary info) reaching emails, audit descriptions, agent prompts or previews; IBANs stay masked except where the audit rule allows. New personal data needs a GDPR export contributor and a deletion path. Check table ownership (no section touches another's tables) and migration behavior against the data already in QA and prod.

## 5. Report verified, consequential findings

Each finding needs severity, a precise location and impact. A finding about behavior also says who here would run into it, doing what, in a normal year. If nobody would, it isn't a finding, however possible the code makes it. Someone trying to get in who shouldn't counts as somebody. A broken repository rule is a finding either way. Exclude cosmetic preferences and speculative improvements. Fix or explicitly dismiss each finding with a reason; accepted risks require Peter's ownership.

**Not findings here:** a missing guard on a cheap `[AllowAnonymous]` read with no data-leak risk; pagination or query tuning at this scale; a missing concurrency token or row version (adding one is itself a finding); users without an email; EF-InMemory tests.

## 6. Make review converge

Review the whole change initially, then focus on fixes and affected behavior. Report a defect's full scope together. Don't repeat resolved findings. After three unsuccessful rounds, stop automatic iteration and reassess the approach with Peter; unresolved defects remain unresolved.

### Triaging findings

A finding from Codex, Claude, Gemini or a person is a hypothesis, not a work item.

1. **Verify it against the code.** What doesn't reproduce is declined as wrong.
2. **Judge it.** Fix real, in-scope defects: bugs in code the PR touched, broken hard or review rules, drift from the linked spec. Decline what is unrelated (file it if real), never observed and self-healing, on a path that never runs, against project posture, or pure style. Cheap to fix is not a reason to fix. Decline what [nobody here would run into](#5-report-verified-consequential-findings), and don't file it or leave it for a later PR.
3. **The bar rises each round**; the gates are in [`/fix`](.claude/skills/fix/SKILL.md).
4. **Every finding ends with a disposition** in its own thread. A delegated fixer gets only the findings judged worth fixing.

### Answering findings

- Fetch top-level comments, inline comments and formal reviews; they are separate calls.
- Reply in each finding's thread with a one-line disposition and the fix sha, and resolve the thread in the same step, whatever the outcome. Leave open only what still waits on someone. A finding restated later gets a reply in both threads.
- React on each hosted Codex finding: 👍 if its claim is right, even when you change nothing; 👎 only if the claim about the code is false.
- Leave review requests to T3. It reviews Peter’s PRs when ready and reassesses substantial changes. Do not summon hosted Codex by comment.
- Treat comments marked **T3 review** from `peterdrier` as automated findings. Record the SHA each review covered. Clean T3 reviews post nothing.
- Findings in a top-level comment have no thread: answer with one follow-up comment saying what was fixed (sha), what was not and why.

## 7. Approve and release according to risk

Human judgment covers sensitive changes and architectural decisions. Approval applies to the reviewed revision. For this app, assess duplicate Cron job execution, partial failure mid-job, repeated email sends, Google Workspace and Holded sync side effects, and migrations running against existing rows on QA and prod. Specify how to detect and recover from failure; reverting code may not recover data, and a merged migration cannot be reverted.

## 8. Learn from escapes and noise

Turn confirmed regressions into analyzers, tests and reviewer cases. Move recurring findings to the doc that owns the rule ([routing order](memory/META.md#where-a-rule-goes)). Track missed defects and false positives alongside review effort.

## Review output

Every review ends with the tier, the finding count, actionable findings ordered by severity, the verification performed and material gaps. Say plainly when there is nothing to fix.
