---
name: "Debt you won't fix now goes in a ledger"
description: "Tech debt spotted mid-task goes in a ledger (section's `Docs/debt.yml`, or central `debt-ledger.yml`) for `/debt-sweep`; code judged sound is not debt."
---

Pick the ledger by where the fix lives: one section (any section, not only yours) → its `Docs/debt.yml`; several sections, Base, Shell or shared tests → `inbox:` in [debt-ledger.yml](../../docs/architecture/debt-ledger.yml); a recurring class → its `themes:`.

Entry shape and ids: [debt-sweep](../../.claude/skills/debt-sweep/SKILL.md#adding-debt-to-the-ledger-any-session-any-time). Don't leave debt in a chat or PR comment, and don't derail the task to chase it. Not debt: sound code, and derived counts in docs, which are deleted on sight.
