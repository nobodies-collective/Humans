---
name: "Every change arrives by PR"
description: "HARD RULE. Feature branch + PR for every change, even trivial ones and `memory/**`-only ones. `main` rejects a direct push from anyone."
---

No change is too small: typos, dev scripts, docs and atoms included. A rule change rides the PR whose work surfaced it, or gets its own small one; an all-Markdown diff skips the build.

**Why:** merging deploys to QA. A direct push skips review, the preview and the bots ([build.md](../../docs/architecture/build.md#invariants)).
