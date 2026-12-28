---
name: "EF migrations are generated, never hand-written"
description: "HARD RULE. Any schema change, `dotnet ef` command, or migration/snapshot file: EF generates every line and it is committed verbatim. This is the one migration rule."
---

Only `dotnet ef migrations add` writes migration, designer and snapshot files. Never edit, reorder, rename, comment, restore or delete one by hand, and never add `migrationBuilder.Sql(...)`. No exceptions.

- Wrong output: fix the model, then regenerate.
- Merged to `main`: frozen. Fix it with a new generated migration on top.
- Merged main mid-PR: `migrations remove` is unsafe; use [`/ef-regen`](../../.claude/skills/ef-regen/SKILL.md).
- Run the [`ef-migration-reviewer`](../../.claude/agents/ef-migration-reviewer.md) before committing.
- The tools can't produce it: ask Peter.

**Why:** a hand-touched migration passes tests, then breaks every later one built on it.

Commands and contexts: [database-changes.md](../../docs/architecture/database-changes.md#generating-a-migration).
