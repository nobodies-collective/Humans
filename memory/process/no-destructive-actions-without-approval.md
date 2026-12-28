---
name: "No destructive action without explicit approval"
description: "HARD RULE. No destructive/irreversible action (history rewrite, force-push, branch/file deletion, DB write, runtime edit) without Peter's explicit per-instance approval."
---

Before anything that removes information (commits, rows, files, branches, remote resources, runtime state), ask, naming the operation and the target. Approval covers that instance only. "Cruft" or "stale" describes a state; it is not an instruction. Offer the non-destructive way first, such as a new branch.

**Carve-outs:** the squash-merge of a feature PR Peter approved; restarting a cloud session's own branch after its PR merged.

**Why:** an agent told to replace a messy PR squashed away its reviewable history.
