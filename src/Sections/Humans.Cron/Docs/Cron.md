<!-- freshness:triggers
  src/Sections/Humans.Cron/**
  src/Humans.Base/Interfaces/ICronRunNow.cs
-->
<!-- freshness:flag-on-change
  Jobs with no schedule (ICronRunNow), the overlap rule, restart behavior, and the 90-day run history.
-->

# Cron

## Purpose

Cron runs the work that nobody starts by hand: sending queued email, checking who is still a member, deleting data that is too old. Sections bring the jobs; Cron runs them on time and remembers how each run ended.

**What good looks like.** Every job runs when it should. Board and Admin can see on one page what ran, what failed and what comes next. Nobody has to ask a developer whether a job is working.

**Deliberate choices.** A failed run is shown and not repeated before its next time, because a job that fails would often fail again. An Admin can run a job by hand, and that is recorded, because some jobs delete members' data. Cron keeps the kind of error and not its text, which can contain personal data.

**Out of scope.** What a job does and why: each section describes its own. How sections add a job is in [background jobs](../../../../docs/features/global/background-jobs.md).

## Invariants

- **Cron-1.** A job never runs twice at the same time.
- **Cron-8.** A job that was due while Humans was down is skipped, unless an Admin runs it by hand.
- **Cron-3.** Every run of a job is recorded with its start and its end.
- **Cron-9.** A run that was not finished when Humans stopped is marked as interrupted at the next start.
- **Cron-4.** A failed job waits for its next scheduled run unless an Admin runs it by hand.
- **Cron-5.** Running a job by hand from `/Cron` is audited under the Admin who did it.
- **Cron-6.** A job acts as the system, never as the person who started it.
- **Cron-7.** The records of job runs hold nothing about members.
- **Cron-10.** The records of job runs are kept for 90 days.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board, Admin | See every job, its schedule and its runs on `/Cron`, or through the agent tools `cron` and `cron_job` |
| Admin | Run a job now |

## Negative Access Rules

- An agent tool **cannot** run a job, not even for an Admin.
- Nobody but Board and Admin **can** see the scheduled jobs.

## Concepts

- **Job**: a piece of work a section contributes, with a name, a schedule and a description.
- **Schedule**: when it runs, in UTC. A job without one runs only when its section starts it.
- **Run**: one execution: on schedule or started now.
- **Skipped**: the job was still busy when its next time came.
- **Broken**: the job cannot run because its schedule or its code is wrong.

## Triggers

- **A failed job run** shows red on `/Cron`.
- **A job in which one part fails** still runs its other parts, and counts as failed.
- **A job that cannot copy everything from an outside service** leaves the last good copy in place, and the page shows the error and how old the copy is.

## Architecture

**Owning services:** `CronService` (reads, Run now, the record), `CronScheduler` (the clock), `CronRunner` (runs one job at a time)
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
