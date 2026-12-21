# PR-tending conventions for Humans

Read by the session tending a PR it opened, before acting on any CI or review event. Where a
skill's PR guidance (including `pd:steward`) conflicts with this file, this file wins.

## Who decides

- **Peter merges.** Never merge without his explicit go for that PR, and never offer to: report
  the state and stop. Only he raises the review-round ceiling ([below](#review-round-budget)).
- A question from Peter gets an answer, not a commit
  ([peters-working-rules](../docs/architecture/peters-working-rules.md)).
- A builder skill may set a lower ceiling (`/debt-review`: 3, section-doctor unattended: 3);
  it goes in every worker brief as `Ceiling: <c>`. Read the budget's 4 as `c-1` and 5 as `c`.
- Never schedule check-ins on a subscribed PR (cron, wakeup, `send_later`): each firing reloads the
  whole context for nothing.

## Triage

Run the [`/fix`](skills/fix/SKILL.md) gates on every unresolved thread and print its triage
table into the report file. Posture and mechanics: [`REVIEW.md`](../REVIEW.md#6-make-review-converge).

## Review-round budget

An unattended PR gets at most **five review-round commits**. Count before acting on any CI or
review event.

- **A round** is a commit pushed in response to an automated finding or a CI failure, once the PR's
  own work is complete. Not rounds: Peter's instructions, finishing the PR's own deliverable,
  rebases, merges of main, conflict fixes. A maintainer instruction does not reset the count.
- One round is one commit; batch its fixes. It carries a `Review-round: <n>` trailer. Count them with
  `git log origin/main..HEAD --format=%B | grep -c '^Review-round:'`; where trailers and the PR's
  history disagree, the history wins.
- At 4 spent: the last commit. Read every open finding and spend it on the most serious.
- At 5: no triage, no patch. One comment (open items, what you'd do, what needs deciding),
  unsubscribe, stop.

## CI and GitHub traps

- **Never poll `gh pr checks`** in conversation turns. Use the session's PR events, or one background
  `gh pr checks <N> --watch --interval 60`.
- **A failing test gets fixed**, whoever broke it. "Pre-existing on main" is no excuse, and skipping
  is not a fix.
- **Before a merge Peter asked for,** read base and state in one call:
  `gh pr view <N> --json baseRefName,mergeable,mergeStateStatus,statusCheckRollup`. A squash onto a
  dead lane branch also reports `MERGED`. The base must be `main`.
- **A huge diff of files the PR never touched** is a stale merge base. Compare with
  `git diff --stat $(git merge-base origin/main HEAD) HEAD`, then merge current main and push.
- **A PR from a fork** (`gh pr view <N> --json isCrossRepository,maintainerCanModify`): push to the
  contributor's remote; a push to `origin` succeeds but never reaches the PR. If you can't modify it,
  ask Peter.
- **Never push to or `update-branch` a Dependabot branch;** Dependabot then closes the PR.

## Verification gate

Before any push, both clean, against a fresh build:

```bash
dotnet build Humans.slnx -v quiet            # grep "Error(s)": 0
dotnet test Humans.slnx -v quiet --no-build  # no "Failed!"
```

Skipped `Humans.Integration.Tests` entries are by design, not a failure
([`build.md`](../docs/architecture/build.md#operations)).

## Workspace and push

- Locally, reuse the PR's own worktree
  ([`always-use-worktree`](../memory/process/always-use-worktree.md)); a cloud run uses the repo root.
- "Commit and push" means push in the same turn.
