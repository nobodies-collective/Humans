<!-- freshness:triggers
  src/Sections/Humans.Problems/**
  tests/Humans.Problems.Tests/**
-->
<!-- freshness:flag-on-change
  Caller authorization, failure isolation, local links and the AdminProblems slot.
-->

# Problems

## Purpose

Problems is the panel at the top of the admin dashboard that says what is wrong right now and where to fix it. Each section checks its own affairs and reports what it finds.

**What good looks like.** An admin opens the dashboard and sees at once whether something needs them. Each line says what is wrong in one sentence and links to the page that solves it. When it is solved, the line is gone.

**Deliberate choices.** A problem cannot be ticked off or hidden; it disappears when it is fixed. When a check itself fails, the panel says so, because an empty panel must mean that all is well. People see only problems they can do something about.

**Out of scope.** Work waiting for one person (Notifications), reports by members (Issues), and logs (Debug).

The behaviour was agreed in the [notification board design](../../Humans.Notifications/Docs/features/notification-board.md).

## Invariants

- **Problems-1.** A problem is shown exactly as long as the section that owns it still finds it.
- **Problems-2.** The panel is hidden only when every check worked and none found a problem.
- **Problems-3.** One failing check never hides the problems other sections found.
- **Problems-4.** People see only the problems that their roles let them handle.
- **Problems-6.** A failed check for a problem is hidden from people who may not see that problem.
- **Problems-5.** A problem's text never names a person who left or says why they left.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone who may open the admin dashboard | See the problems each section allows them to see |

## Negative Access Rules

- A link in the panel **cannot** give access; the page it opens checks again.
- Nobody **can** dismiss or postpone a problem.

## Concepts

- **Problem**: something wrong at this moment, with the section it belongs to, how urgent it is, one sentence and one link.
- **Incomplete result**: at least one check failed, so the panel says that not everything could be checked.

## Triggers

None: the checks run when somebody opens the dashboard.

## Architecture

**Owning services:** `ProblemsProvider` (asks every contributing section)
**Owned tables:** None: orchestrator over `IProblemsFanout`.
**Caching:** none.

| Public interface | For |
|---|---|
| `IProblemsFanout` | Sections that report problems |

What the code does on purpose, and a change could easily break:

- **The contributing section checks the caller before it reads anything**, and returns nothing to someone who may not see it.
- **A problem whose key has no `/`, or whose link goes outside Humans, is dropped** and makes the result incomplete. Keys start with the section's name, so two sections never use the same one.

## Reference

- [Data access](data-access.md): how the checks are collected
