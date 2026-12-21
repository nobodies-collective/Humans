# SECTION-TEMPLATE — How to write a section invariants doc

Every `src/Sections/Humans.<Section>/Docs/<Section>.md` describes one section of the app. Each doc serves **two readers**: a human (or AI) trying to understand the section's contract before changing it, and a reviewer checking a PR against that contract. Keep it terse, concrete, and authoritative — this is not a narrative, it is a set of invariants.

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

# <Section Name> — Section Invariants

<!-- One-sentence purpose of the section. Optional but helpful. -->

## Concepts

- A **<Primary Entity>** is ...
- ...

<!--
Required. Define the domain vocabulary this section owns. Entities, enums,
singletons, lifecycle terms ("Draft then Active then Closed"). Keep each bullet
to one or two sentences. Field-level detail belongs under `## Data Model` below.
-->

## Data Model

### <Primary Entity>

**Table:** `<table_name>`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ... | ... | ... |

**Indexes / constraints:** ...

**Cross-section FKs:** `<Field>` → `<OtherSection.Entity>` (Other Section).

### <Enum owned by this section>

| Value | Int | Description |
|-------|-----|-------------|
| ... | ... | ... |

<!--
Required if the section owns any tables. One subsection per entity / enum /
value object this section OWNS. Field-level detail (types, defaults, indexes,
constraints, serialization rules) lives here.

Rules:
1. One section owns each entity. If another section needs to read it, it calls
   the owning section's public service interface — never joins the table.
2. Enums owned by this section live here too; a cross-section enum is
   documented by the section that hosts it (e.g. Audit for AuditAction).
3. If the entity is append-only per design-rules.md, *Append-only entities*, say so and name the
   enforcement (DB trigger, repository shape).
-->

## Routing

<!--
Optional. Include ONLY when the URL-to-controller mapping is non-obvious
(Profiles: /Profile/Me vs /Profile/{id}, Google: /Google vs /Google/Teams/{slug}/Resources)
or when multiple controllers serve one section. If the section has a single
conventional controller, skip this heading entirely.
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

## Invariants

- **<Section>-1.** <one plain-English sentence that must always be true>
- **<Section>-2.** ...

<!--
Required. The domain rules a reviewer checks a PR against. Every bullet clears
the bar in "The invariant bar" below: one plain sentence, true even if the code
were rewritten, broken only by a bug a member would feel, and not a repo-wide rule.
Every bullet has an ID: see "Invariant IDs" below.
Algorithms and workflows go in `Docs/features/`.
-->

## Negative Access Rules

- <actor> **cannot** <action> ...
- ...

<!--
Required. A short, explicit "cannot" list, kept apart from Actors & Roles and
Invariants: an affirmative list omits privileges silently, this one makes each
refusal explicit and greppable. One refusal per bullet. Always bold **cannot**.
-->

## Triggers

- When <event>, <side effect> ...
- ...

<!--
Required. Side effects and cascades — "when X happens, Y must happen." Covers
audit writes, notification fan-out, cross-section reconciliation, background
jobs, email sends. If this section owns zero triggers, write "None — this
section is a pure read/write surface with no side effects." (rare).
-->

## Cross-Section Dependencies

- **<Other Section>**: <what this section reads or calls via which interface>
- ...

<!--
Required. One bullet per other section this one talks to, naming the
dependency direction and the interface used. Concrete is better than abstract:
"calls `IUserService.GetUserInfosAsync`" beats "integrates with Users." Required
whether the dependency is strong (shared writes) or weak (display labels only).
-->

## Architecture

**Owning services:** `<ServiceA>`, `<ServiceB>`
**Owned tables:** `<table_a>`, `<table_b>`

### Public contract

A section's `Contracts/` (or `.Contracts` leaf) is its whole public face. If other sections consume this section, define `I<Section>Service` containing only the methods external sections call, returning section-owned projections (DTOs / `*Info` types), never EF entities. Add `I<Section>Write` only where another section genuinely must write (prefer the owning section's own view components, so the write stays internal). Everything else is the internal `I<Section>Management`. Same impl class; DI registers each face. See [`design-rules.md`, *Layers and projects*](../architecture/design-rules.md#layers-and-projects).

| Public interface | Methods | Notes |
|---|---:|---|
| `I<Section>Service` | N | Read contract; "—" if section is not cross-section-consumed |
| `I<Section>Write` | N | Optional; "—" unless a cross-section write is unavoidable (state why) |

<!--
Required. The ownership footer. This doc is the record of which services and tables
the section owns (`docs/architecture/design-rules.md`, *Service ownership*). If the section owns no
tables, write "None — orchestrator over <list of services>." If this section
gains or loses a table, update this footer in the same commit.
-->

### How it is built

- `I<Section>Repository` (impl in `src/Sections/Humans.<Section>/Data/`) is the only code that touches this section's tables.
- **Decorator decision** — one of:
  - `Caching<Section>Service`, per `design-rules.md`, *Section caching pattern*.
  - No caching decorator. Rationale: <low-traffic, admin-only, sequential queue drain, etc.>

<!--
Implementation facts belong here, not under Invariants. Add
`### Repository surface` only when the shape is non-obvious (e.g. CityPlanning's
atomic "polygon + history" write).
-->
```

---

## The invariant bar

A bullet under `## Invariants` passes all of these, or it does not go in:

1. **One sentence, in plain language.** No run-ons, no multi-paragraph essays.
2. **Still true if the code were rewritten.** No C# methods, cache mechanics, cancellation or other plumbing; those go under Architecture, if anywhere.
3. **Breaking it is a bug a member would feel**: wrong access, wrong money, lost or leaked data, a broken promise.
4. **Not already a repo-wide rule.** Localization, cancellation tokens and repository access hold everywhere; don't repeat them per section.
5. **Says what is true, not what a PR did.** "Remains unchanged", "retains existing behaviour" and "now also" are changelog, not invariants.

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

1. **Invariants are present tense, not aspirational.** "A department can have at most one management role" — not "a department should have..." or "we plan to enforce...". If it's aspirational, it belongs under Architecture, not Invariants.
2. **Ownership is stated here.** The Architecture footer in this doc is the record of the section's owned tables; `service-data-access-map.md` carries the context-to-table rollup. If you add a new table to a section, update the footer in the same commit.
3. **Cross-section dependencies name the interface.** "Calls `IProfileService.GetByUserIdsAsync`" — not "reads profiles" or "integrates with Profiles." The interface name is the contract; the word "integrates" is a code smell.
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
- **No deploy / infra notes.** [`build.md`](../architecture/build.md) owns deployment; section docs describe the section as it runs, not how it ships.
- **No "before" state.** Section docs describe the current architecture only. The history is in git.

Note: **entity field tables DO belong here** (under `## Data Model`). A section that owns a table owns the field list for that table.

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
