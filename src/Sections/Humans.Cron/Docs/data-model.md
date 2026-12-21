<!-- freshness:triggers
  src/Sections/Humans.Cron/Domain/**
  src/Sections/Humans.Cron/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The table Cron owns and what its fields mean: review when the entity or its EF configuration changes.
-->

# Cron data model

The rules are in [Cron.md](Cron.md).

## CronRun

One run of one job.

**Table:** `cron_runs`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| JobId | string (100) | The job's name, such as `cron-runs-prune` |
| Trigger | CronRunTrigger | Stored as string (16) |
| StartedAt | Instant | |
| FinishedAt | Instant? | Null while running |
| Result | CronRunResult | Stored as string (16) |
| ErrorType | string (200)? | The exception's type name; its message is only in the logs |

**Indexes:** `(JobId, StartedAt)`, `StartedAt`.

## CronRunTrigger

| Value | Description |
|-------|-------------|
| Schedule | Its time came |
| CatchUp | Its time passed while the app was down |
| RunNow | An Admin or the job's own section started it |

## CronRunResult

| Value | Description |
|-------|-------------|
| Running | Not finished |
| Succeeded | |
| Failed | |
| Skipped | The previous run was still going |
| Interrupted | The app stopped during the run |
