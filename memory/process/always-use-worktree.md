---
name: "Local work happens in a worktree"
description: "HARD RULE (local only). Branch work and PR fixes happen in a `.claude/worktrees/<name>` worktree off `origin/main`; the main checkout is read-only. Cloud runs use the repo root."
---

**Local:** `git worktree list`, then `git worktree add -b <slug> .claude/worktrees/<slug> origin/main`, before exploring. For a PR, use its head branch. Scope Glob and Grep to the worktree's path.

**Cloud** (`CLAUDE_CODE_REMOTE=true`): `git checkout -b <branch> origin/main` in the repo root. Read "worktree" elsewhere as the repo root.

**`Agent(isolation:"worktree")`** forks from `origin/main`, not your branch, and an idle one without commits is removed. For a swarm on one branch, share one worktree with edit-only workers and build yourself.

**Why:** parallel sessions share the clone.
