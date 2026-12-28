# How `memory/` Works

A small set of project rules that cut across sections and have no better home. Each rule is one file with a trigger; `INDEX.md` lists them one line each. `AGENTS.md` says when to scan the index; an atom's body is the second read, when its trigger matches.

## Where a rule goes

When a new durable rule surfaces, take the first home that fits:

1. **The owning section's `Docs/<Section>.md`**, if the rule is about one section. A domain rule is one plain sentence under `## Invariants` that passes [the invariant bar](../docs/sections/SECTION-TEMPLATE.md#the-invariant-bar).
2. **The existing doc or skill that owns the subject:**

   | Subject | Home |
   |---|---|
   | Architecture, contracts, caching, storage, naming | [`design-rules.md`](../docs/architecture/design-rules.md) |
   | Schema and data changes | [`database-changes.md`](../docs/architecture/database-changes.md) |
   | Analyzers, architecture tests, test style | [`code-analysis.md`](../docs/architecture/code-analysis.md) |
   | What a reviewer rejects | [`code-review-rules.md`](../docs/architecture/code-review-rules.md) |
   | Review handling | [`REVIEW.md`](../REVIEW.md) |
   | Tending a PR | [`.claude/steward.md`](../.claude/steward.md) |
   | Build, CI and deploy | [`build.md`](../docs/architecture/build.md) |
   | Terms and product wording | [`CONTEXT.md`](../CONTEXT.md) |
   | Views and styling | [`DESIGN.md`](../docs/design/DESIGN.md), [`screen-rules.md`](../docs/design/screen-rules.md) |
   | One workflow or runner | its `.claude/` skill or `docs/maintenance/` doc |

3. **An atom here, as the last resort:** a cross-cutting, task-triggered gotcha that none of the above would hold.

Never per-machine agent memory: it doesn't sync. Never a new topic doc. Peter's two rules files are his alone; LLMs never edit them. `AGENTS.md` holds only what every conversation needs.

If an analyzer already enforces the rule, write nothing: its message is the doc.

## What an atom looks like

Filename: kebab-case, easy to grep. Bucket: `architecture/` (how code is shaped), `code/` (idioms and gotchas), `process/` (git, PRs, data, agent operation).

```markdown
---
name: "<the rule in a few words>"
description: "<when to read this: the trigger, at most 180 characters, same text as its INDEX line>"
---

<The rule, in one or two imperative sentences, and how to apply it.>

**Why:** <one or two sentences, enough to judge an edge case.>
```

- **At most about 100 words**, code samples aside. Longer means it belongs in a canonical doc; link to it.
- **Current state only.** No dated quotes, incident stories or PR numbers.
- **"HARD RULE" only for a real one:** no exceptions without Peter, and breaking it does lasting harm.

## Adding, changing, removing

- Add: write the atom and its INDEX line in the same commit.
- Change the trigger: update the frontmatter and the INDEX line together; the text is identical.
- Remove: delete the file, its INDEX line and every link to it together.

`INDEX.md` and the files match one to one. Atoms land by PR like everything else ([`no-direct-to-main`](process/no-direct-to-main.md)).

## Writing any doc

- **One home per fact.** Other docs link to it; they don't restate it.
- **What is, not how it got here.** No "moved from", "no longer", "new this sweep" or PR numbers as provenance. A date or reference is allowed only for a live pending item. Exempt: dated design records, and the `## History` table in a section's `health.md`.
- **No derived numbers.** Never write a count of a list on the page, a total row, or the size of a set the code owns: name the items or say "all of them". Delete one on sight; never refresh it, log it or ask about it.
