# SECTION-TEMPLATE — How to write a section doc

Every `src/Sections/Humans.<Section>/Docs/<Section>.md` describes one section of the app. Each doc serves **two readers**: a human (or AI) trying to understand the section's contract before changing it, and a reviewer checking a PR against that contract. Keep it terse, concrete and authoritative.

**A section doc is not a historical log.** It says what is true now. The git log is the history, and nothing else is. Anyone who needs to know what changed, why, or what was there before looks on GitHub.

**The order is by importance.** A reader who stops early should have read what matters most: what the section is for, the rules it keeps, who may do what. How it is built comes last.

> **This file is a template, not a section.** When adding a new section: copy the canonical shape below into a new `SectionName.md`, fill in each required heading, and delete any optional headings you do not need. Keep the order of the required headings exactly as shown — reviewers rely on it.

---

## Why sections exist (and why this doc matters)

The codebase is organised by **section**, not by layer. A section is a vertical slice — entities, services, repositories, controllers, views, tests — that shares a single owner. The section docs are the **authoritative contract** for each slice.

Sections are the primary mechanism for keeping the app out of spaghetti as it grows. The enforcement story has three parts:

1. **`docs/architecture/design-rules.md`** defines the architectural laws that apply to every section (*Service ownership*, *No cross-domain joins*, *Authorization*, *Append-only entities*, *Section caching pattern*).
2. **`src/Sections/Humans.<Section>/Docs/<Section>.md`** applies those laws to one section — who owns what, what invariants hold, and which cross-section interfaces it uses.
3. **Architecture analyzers** (`src/Humans.Analyzers/`) enforce mechanical rules at compile time; shared architecture tests live in `tests/Humans.Web.Tests/Architecture/`.

If a change conflicts with the section doc, **either the change is wrong or the doc is** — both are PR-blocking until one is updated.

---

## Canonical shape

Copy everything between the two horizontal rules below into the new section file. Delete any **optional** heading you do not need; keep every **required** heading even if its bullet list is short.

**The two freshness markers at the top are required, and must come before the `# H1`.** Without them `/freshness-sweep` never sees the doc — and a doc it cannot see reads as *clean*, not as *unchecked*, so nobody finds out.

---

```markdown
<!-- freshness:triggers
  src/Sections/Humans.<Section>/**
-->
<!-- freshness:flag-on-change
  <One line: which invariants of this section are worth re-reading when its code changes.>
-->

# <Section Name>

## Purpose

<What the section is for, in two or three sentences a new member would understand.>

**What good looks like.** ...

**Deliberate choices.** ...

**Out of scope.** ... (and which section does it instead)

<!--
Required, and always first: everything below serves it. No services, tables or
other plumbing. Peter approves the wording. Until he has, mark it as a draft on
the branch; a draft never merges.
-->

## Invariants

- **<Section>-1.** <one plain-English sentence that must always be true>
- **<Section>-2.** ...

<!--
Required. The domain rules a reviewer checks a PR against. Every bullet clears
the bar in "The invariant bar" below: broken means P1 or worse.
Every bullet has an ID: see "Invariant IDs" below.
Algorithms and workflows go in `Docs/features/`.
-->

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any authenticated human | ... |
| <Role> | ... |
| Admin | ... |

<!--
Required. One row per distinct capability bucket. Combine roles on the same
row when they share capabilities ("UsersAdmin, Board, Admin"). Do NOT restate
capabilities for a more-privileged row — use "All <lower role> capabilities.
Additionally ..." so the inheritance is visible.
-->

## Concepts

- **<Term>**: ...

<!--
Required. The words this section uses, one or two sentences each. Definitions
only: no rules (those are Invariants) and no implementation.
-->

## Triggers

- When <event>, <side effect> ...
- ...

<!--
Required. Side effects somebody notices: audit entries, notifications, emails,
background jobs, export and erasure. Not how they are made to happen. If there
are none, write "None."
-->

## Architecture

**Owning services:** `<ServiceA>` (<what it does>), `<ServiceB>` (<what it does>)
**Owned tables:** `<table_a>`, `<table_b>`
**Caching:** <what is held in memory, or "none" and why>

| Public interface | For |
|---|---|
| `I<Section>Service` | <who reads what through it> |
| `I<Section>Write` | <optional: which section writes, and why it must> |

What the code does on purpose, and a change could easily break:

- **<The surprise.>** <Why it is so.>

<!--
Required. This doc is the record of which services and tables the section owns
(`docs/architecture/design-rules.md`, *Service ownership*; the interfaces follow its *Layers and projects*).
Owns no tables: write "None: orchestrator over <services>."
The list is for traps a reader of the code would not see. Which class does what,
DI, cancellation, cache plumbing and what the tests pin are not traps: the code says them.
Leave the list out when there are none.
-->

## Reference

- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections

<!--
Required. Links only, to files nobody needs for understanding the section.
Add `routing.md` and the feature specs where they exist.
-->
```

---

## Files beside the section doc

The section doc is read whole, so it holds only what everyone needs. Look-up material gets its own file and a link under `## Reference`.

- **`data-model.md`**, when the section owns tables: the shape below, one part per entity and enum the section owns. A note says what the name does not; a rule about a field is an Invariant.
- **`routing.md`**, only when the section has too many pages to guess from the controller: one line per route, saying what it shows or does.
- **`authorization.md` and `data-access.md`** are generated. Which other sections this one calls is in `data-access.md`; never list it again.

```markdown
## <Primary Entity>

**Table:** `<table_name>`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ... | ... | ... |

**Indexes / constraints:** ...

**Cross-section FKs:** `<Field>` → `<OtherSection.Entity>` (Other Section).

## <Enum owned by this section>

| Value | Int | Description |
|-------|-----|-------------|
| ... | ... | ... |
```

---

## The invariant bar

**Rules are the guideposts for whoever fixes or builds something here later.** They are the business rules of the section, plus the few technical choices made on purpose. The test: **if this is broken, is it a P1 or worse?** If not, or if it is common sense, leave it out. Every rule is one more thing to maintain, but a section without any gives no direction: two or three is normal for a small one. A bullet under `## Invariants` or `## Triggers` passes all of these:

1. **One plain sentence that says the intention**, in words any member understands. Not every way around it: "Photo ID is required for entry", not a list of who may skip it.
2. **Still true if the code were rewritten.** "Search asks every section for its own results and depends on none of them" is a rule. C# methods, cache mechanics, cancellation and other plumbing go under Architecture, if anywhere.
3. **Not who may open or press what.** The rules are not the permission system; [`authorization.md`](#files-beside-the-section-doc) lists that. The Board and Admins see everything, which Auth says once.
4. **No "cannot" rules.** Say what is true. What people can't do is endless.
5. **Not what goes without saying.** A closed vote takes no ballots, a page that needs a sign-in needs a sign-in, a date is a date, a deadline is an instant. No time zones or clock times.
6. **Nothing for a case that doesn't happen**, and no exceptions for a rare one.
7. **Said once, by the section that owns it.** What holds for every job, audit entry, merge, erasure or data export is in Cron, Audit, Users or Gdpr. One statement is one rule, not five around it.
8. **Says what is true, not what a PR did.** "Remains unchanged" and "now also" are changelog.

Good: "**Camps-1.** A camp lead belongs to the camp, not to one season."
Bad: "`CampService.SetLeadAsync` retains existing lead semantics and invalidates the season cache with `CancellationToken.None`."

Detailed algorithms and workflows belong in `Docs/features/`, never here.

### Invariant IDs

Each invariant starts with a bold ID: the section's name, a hyphen and a number, as in `Camps-1`. Reviews, issues, tests and other docs cite it by that ID.

- **An ID is permanent.** Never renumber, and never reuse a deleted invariant's number; gaps are fine. Rewording keeps the ID; a different rule gets a new one.
- **A new invariant takes the next unused number**, wherever it sits in the list. If two branches take the same number, the one merging second changes its own.
- **A doc without IDs gets them when its invariants are rewritten to the bar**, all at once. Never number only some of them.

### When to touch the doc

Edit `Docs/<Section>.md` only when a change made an existing statement in it false, or introduced a new domain rule a member would notice. Never append a summary of what the PR changed. A fix with no such effect needs no doc edit. Check the feature spec the same way.

---

## Authoring rules

Rules that apply when writing or updating any section doc:

1. **Invariants are present tense, not aspirational.** "A department can have at most one management role" — not "a department should have..." or "we plan to enforce...". What the section aims for goes under Purpose, *What good looks like*.
2. **Ownership is stated here.** The Architecture footer in this doc is the record of the section's owned tables; `service-data-access-map.md` carries the context-to-table rollup. If you add a new table to a section, update the footer in the same commit.
3. **Nothing the code or a generated file already says.** Method lists, dependencies and who-calls-what go stale and nobody reads them.
4. **No violations list.** Debt goes in the section's `debt.yml`, not in this doc.
5. **Terse wins.** Every bullet that could be shortened without losing meaning should be.
6. **Current state only.** No emojis, narrative, commentary, dates, PR numbers, or "used to" / "no longer". A date or reference is allowed only for a live pending item.
7. **No derived numbers.** Never count a list, a table or a set the code owns.
8. **Link to specs, do not duplicate.** Workflows belong in `Docs/features/<feature>.md`; product wording belongs in [`CONTEXT.md`](../../CONTEXT.md).

---

## What sections do NOT contain

Explicit out-of-scope list, to keep docs from drifting into other files' territory:

- **No workflow diagrams.** State machines live under `src/Sections/Humans.<Section>/Docs/features/<feature>.md`. The section doc states "Status follows: Submitted → Approved/Rejected" and stops.
- **No implementation walk-throughs.** If a PR needs one, it goes in the PR description, not the section doc.
- **No open questions, TODOs, "thinking about..." notes.** Those are issues on GitHub.
- **No demo data.** That is in [`tests/Humans.DemoData`](../../tests/Humans.DemoData/README.md).
- **No repo-wide mechanics.** Localization, cancellation, save recovery, cache plumbing and DI work the same everywhere.
- **No deploy / infra notes.** [`build.md`](../architecture/build.md) owns deployment; section docs describe the section as it runs, not how it ships.
- **No "before" state.** Section docs describe the current architecture only. The history is in git.
- **No field tables, route tables or dependency lists.** See *Files beside the section doc*.

---

## Adding a new section

When a new major section is introduced:

1. **State its owning services and owned tables** in the Architecture footer of its `Docs/<Section>.md` in the same PR that introduces it.
2. **Copy the canonical shape** above into `src/Sections/Humans.<Section>/Docs/<Section>.md` and fill it in.
3. **Give it its own `Humans.<Section>` project with a repository** from the first commit, per `design-rules.md`.
4. **Write a feature spec** in `Docs/features/<feature>.md` for each non-trivial feature, in the same PR: business context, user stories with acceptance criteria (including a refusal or retry), workflows, related features. Cross-section specs go in `docs/features/global/`. Bug fixes and small refinements need none.
5. **If the section owns user-scoped tables**, implement `IUserDataContributor` per `design-rules.md`, *Personal data obligations*. The architecture tests (`GdprExportDependencyInjectionTests`) will fail until it is wired up.
6. **If the section needs resource-based authorization**, add a `<Section>AuthorizationHandler` + `<Section>OperationRequirement` pair per `design-rules.md`, *Authorization*. Do not invent a new auth pattern.
7. **Every new page gets a nav link.** `AGENTS.md`, *Hit every surface*, *Navigation*. This applies the moment the section introduces its first controller.
