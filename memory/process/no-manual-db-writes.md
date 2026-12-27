---
name: "No manual database writes, anywhere"
description: "HARD RULE. No manual DB writes, psql or admin edits, `__EFMigrationsHistory` patches or fix-up migrations in any environment. Check recovery authority separately."
---

This covers production, QA, previews and local dev, and hand-seeding test data. Normal application code writing through its repository is fine.

- Need test data: use [`tests/Humans.DemoData`](../../tests/Humans.DemoData/README.md) or a dev seeder.
- A failed migration: keep the environment and logs, and escalate to its owner. A preview's lifecycle gives no authority to drop or recycle a shared environment.

**Why:** an out-of-band write leaves a database in a state no code produced, so the next migration may behave differently.
