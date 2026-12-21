<!-- freshness:triggers
  src/Sections/Humans.Cron/**
  src/Humans.Base/Interfaces/ICronRunNow.cs
-->
<!-- freshness:flag-on-change
  Jobs with no schedule (ICronRunNow), the overlap rule, the catch-up rule, and the 90-day run history.
-->

# Cron

## Purpose

Cron runs the work that nobody starts by hand: sending queued email, checking who is still a member, deleting data that is too old. Sections bring the jobs; Cron runs them on time and remembers how each run ended.

**What good looks like.** Every job runs when it should, also after the app was down. Board and Admin can see on one page what ran, what failed and what comes next. Nobody has to ask a developer whether a job is working.

**Deliberate choices.** A failed run is shown and not repeated before its next time, because a job that fails would often fail again. An Admin can run a job by hand, and that is recorded, because some jobs delete members' data. Cron keeps the kind of error and not its text, which can contain personal data.

**Out of scope.** What a job does and why: each section describes its own. How sections add a job is in [background jobs](../../../../docs/features/global/background-jobs.md).

## Invariants

- **Cron-1.** A job never runs twice at the same time.
- **Cron-2.** A job whose time passed while the app was down runs once when the app starts again; a job that has never run waits for its normal time.
- **Cron-3.** Every run is recorded with its start, its end and how it ended; a run the app died in is recorded as interrupted.
- **Cron-4.** A failed run is not repeated before the job's next time.
- **Cron-5.** Running a job by hand from `/Cron` is audited under the Admin who did it.
- **Cron-6.** A job acts as the system, never as the person who started it.
- **Cron-7.** Run records hold nothing about members and are kept for 90 days.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board, Admin | See every job, its schedule and its runs on `/Cron`, or through the agent tools `cron` and `cron_job` |
| Admin | Run a job now |

## Negative Access Rules

- The Board **cannot** run a job.
- An agent tool **cannot** run a job, not even for an Admin.
- Any other member **cannot** see the jobs.

## Concepts

- **Job**: a piece of work a section contributes, with a name, a schedule and a description.
- **Schedule**: when it runs, in UTC. A job without one runs only when its section starts it.
- **Run**: one execution: on schedule, caught up after downtime, or started now.
- **Skipped**: the job was still busy when its next time came.
- **Broken**: the job cannot run because its schedule or its code is wrong.

## Triggers

- **A failed run** shows red on `/Cron` and is logged with its error.
- **Every day at 03:50 UTC** run records older than 90 days are deleted.

## Architecture

**Owning services:** `CronService` (reads, Run now, the record), `CronScheduler` (the clock and catching up), `CronRunner` (runs one job at a time)
**Owned tables:** `cron_runs`
**Caching:** the list of jobs is read once at start-up.

| Public interface | For |
|---|---|
| `ISectionJobs` (in Base) | Sections that contribute jobs |
| `ICronRunNow` (in Base) | Sections that start one of their own jobs, at once or after a delay |

What the code does on purpose, and a change could easily break:

- **Work waiting to start is held in memory only.** A restart drops it, so nothing may depend on it alone.
- **Two ways to start now behave differently.** Run now on the page does nothing when the job is busy; `ICronRunNow` waits its turn.
- **`Cron:SchedulerEnabled` switches the schedule off** for test hosts. Run now still works.
- **A broken job never stops the app from starting**; it shows on the page.
- **On shutdown Cron waits for running jobs**, so a job should check the stop signal between units of work.

## Reference

- [Data model](data-model.md): table and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table
