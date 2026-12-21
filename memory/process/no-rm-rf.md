---
name: "No recursive forced deletes"
description: "HARD RULE. Never `rm -rf` or any recursive forced delete. `dotnet clean` for build output, `git worktree remove` for worktrees."
---

Equivalents count (`find … -exec rm`, `Remove-Item -Recurse -Force`). A hook blocks them, even as text in a commit message: use `git commit -F`.

- **Build output:** `dotnet clean Humans.slnx -v quiet`, but never in a cloud container ([why](phantom-razor-errors.md)).
- **Worktrees:** `git worktree remove <path>`. If it fails and the folder is completely empty, `rmdir` it. Otherwise paste the error to Peter and stop: no killing processes, no retries.

**Why:** there is no undo, and "in use" means someone is using it.
