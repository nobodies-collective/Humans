---
name: "No schema changes during the event"
description: "HARD RULE. Build week through strike: no deploy with a pending EF migration. An unavoidable one needs a confirmed pre-deploy snapshot, an awake admin, and Peter's go."
---

Any `Up()` counts, `AddColumn` included. Code-only deploys are fine. Before planning a deploy in that window, check for pending migrations; if there are any, the answer is "after the event" unless every condition in [database-changes.md](../../docs/architecture/database-changes.md#during-the-event) holds.

**Why:** migrations run at start-up on the only instance. A bad one takes the app down in the week people depend on it most.
