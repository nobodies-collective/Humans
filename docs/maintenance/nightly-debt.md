# Nightly tech-debt sweep

Do the sweep in the current T3 automation thread using its selected model. Use the thread's tools for repository work, measurement, tests, and PR delivery. Keep execution and progress in this thread. Do not start the legacy cron runner, a systemd unit, a nested Codex worker, or another T3 thread. Codex subagents are allowed under the sweep policy's [Luna helper rules](../../.codex/prompts/daily-debt.md#optional-luna-helpers). No runner configures them here, so spawn each with a short descriptive task name, model `gpt-6-luna`, and medium reasoning. T3 owns the schedule, execution environment, and model selection.

## Prepare

1. Read [AGENTS.md](../../AGENTS.md), the [debt sweep standing policy](../../.claude/skills/debt-sweep/SKILL.md), the [sweep policy](../../.codex/prompts/daily-debt.md), and the [debt ladder](../../.codex/prompts/debt-ladder.md). Use their work selection and quality rules. This job owns execution, quota checks, continuation, and publication in place of the legacy prompt's worker and wrapper instructions.
2. The schedule runs once per day. Manual runs are allowed on any day. List open PRs across all dates and check their head branches for the `codex/daily-debt/` prefix. If any match, report the open PR and stop. Closed and merged PRs do not block a run.
3. Check quota before starting branch work. Fetch `origin/main`, start from it in a clean feature worktree per repo rules, and record the base commit, initial ledger count, and a work deadline at most 12 hours from the start. Use a fresh `codex/daily-debt/YYYY-MM-DD-HHMMSS` branch named with the UTC start time so same-day runs can coexist. Preserve any existing branches and never force-push.
4. Create a native Codex goal for the whole sweep, including the branch, deadline, and scratch directory in its objective. Keep it active between batches. After reaching a documented stop condition, complete the goal when eligible work has been validated and published, when there is no change to publish, or when publication is blocked under the rules below and you have reported the retained branch and specific blocker. Persist the current batch, Reforge queue, outcomes, and quota policy in scratch so the next goal turn can resume. If native goals are unavailable, carry the same loop in the current turn.

## Quota and progress

Read live Codex quota before starting work and between batches, including after rejected batches. Use a native account-quota tool when available. Otherwise, use a short-lived `codex app-server --stdio` process with a timeout for a read-only RPC. Send `initialize` with a client name and version, await the response, send `initialized`, then call `account/rateLimits/read` and close the probe. The probe only reads account quota.

Apply `quota_stop_reason` in [run-goal.py](../../.codex/cron/run-goal.py) to the live result and current Unix time. Keep its policy state across checks. The cutoff is fixed at the first successful read and recalculated when the weekly reset changes. Post the reported weekly percentage remaining and cutoff after the first check and whenever either changes. When the check reports a stop reason, quota is unavailable, or the work deadline is reached, stop starting new batches and finish validation and publication of eligible completed work.

## Ledger validation

Validate each ledger file independently. In an otherwise valid file, a present `inbox:` with a null value is an empty inbox. A missing `inbox:`, an invalid file or inbox shape, or an unsupported version makes that file unavailable for this run. Preserve it and continue with the other files. Within a valid inbox list, skip individual rows with invalid fields or unknown review tiers. Keep those rows intact and continue with the valid rows in that file. This recovery policy takes precedence over the standing skill's ledger abort rule for the native nightly job.

Report each skipped file or row with its path, ID if available, and reason. If counts exclude an unreadable file, call them partial. After the valid rows, run the usual discovery passes. A skipped item need not be retried on the same input. If a batch cannot pass its checks after diagnosing and addressing the failure, set it aside and keep working on other eligible batches. Run final validation and publish the completed work under the usual gates. Report remaining blockers explicitly. Use `Stop: ledger drained` only if no files or rows were skipped for validation problems.

If final validation fails, diagnose the failure and retry a transient failure once. For a failure introduced by the sweep, repair or revert the offending batch on the sweep branch, then validate the remaining commits and publish them if they pass. If validation still cannot pass, retain the work and report the failing check and branch. Keep all required checks enabled.

## Work and publish

1. Before editing, capture the base commit's Reforge JSON in run scratch. Include `--all` so the queue sees every entry in `groups[].topEntries[]`. Use this same file as `START_JSON` for `score-target.py candidates`, `brief`, and `report`.

   ```bash
   reforge stop
   timeout 30m reforge surface-score --solution Humans.slnx --config reforge.surface-score.json --format Json --all > "$scratch/score-start.json"
   ```

   Work actionable ledger rows first, then follow the ladder for Reforge and further discovery. Apply the ladder's per-batch measurements before committing score-motivated changes and measure the final head against the start baseline. Use the defaults and reporting commands in [score-target.py](../../.codex/cron/score-target.py) and the [score configuration](../../.codex/cron/README.md#surface-score-target).
2. Validate and commit each coherent batch. For Reforge, check the queue's `remaining` output before ending the score pass. If the target is still unmet and candidates remain, continue until a ladder work limit, quota, deadline, or persistent scoring failure applies. A rejected candidate advances the queue. Report a miss with the measured delta, candidate counts, and the specific stop condition. Use `Stop: ledger drained` only if the ledger and configured discovery are drained.
3. When there is substantive work to publish, post that final validation has started. Run the quiet solution build and standard suite per AGENTS.md. Once they pass, recheck for an open sweep PR. If one appeared during the run, report it and leave this run's commits on its local branch. Otherwise, post that publication is starting, then push and open one PR to `main` from this run's branch. Use the repository PR template and the cumulative report from the sweep policy. Include the ledger counts, Reforge delta and target, validation, and stop reason. Use the normal T3 PR tooling and link the PR to this thread.
4. After opening the PR, run the Codex `$spend` skill and post its output unchanged under a `## Nightly cleanup spend` heading. Keep its table as printed, with one row per agent.
5. Report the result and PR URL, including the spend estimate or reporting gap, in this thread. For a skip or no-change outcome, report the reason.
