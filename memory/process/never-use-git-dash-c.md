---
name: "Never use git -C"
description: "HARD RULE. Never use `git -C <path>`, in commands, subagent prompts or skills: `cd` there in its own Bash call, then run plain git."
---

`cd <absolute worktree>` as its own Bash call (the directory persists), then plain `git status`, `git commit` and so on. In a subagent prompt, give the absolute worktree path and say to `cd` there first. No exceptions.

**Why:** wanting `-C` means the shell is in the wrong folder, so builds, searches and edits are too. It also defeats `Bash(git status:*)`-style allowlist prefixes, forcing an approval on every call.
