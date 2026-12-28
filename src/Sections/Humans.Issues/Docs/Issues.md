<!-- freshness:triggers
  src/Sections/Humans.Issues/**
  src/Sections/Humans.Backdoor/Controllers/BackdoorIssuesController.cs
  src/Sections/*/Section.cs
  src/Humans.Base/Caching/CacheKeys.cs
-->
<!-- freshness:flag-on-change
  Issue lifecycle, auto-reopen, role-based section routing, screenshot validation, and reporter-vs-handler authorization — review when Issues service/entities/controllers change.
-->

# Issues

## Purpose

Issues is where a member says that something in Humans is broken, missing or unclear, and gets an answer. The report goes to the people who look after that part of the app, and they talk it through with the reporter in one thread.

**What good looks like.** A member files a report from the page they are on, without knowing who is responsible. It lands with the right people, someone answers, and the reporter is told how it ended. Nobody has to chase a report through chat.

**Deliberate choices.** Each section says which roles handle its reports; Issues keeps no list of its own. A report nobody claims goes to Admin, so none is lost. A reporter sees only their own reports, because reports often contain personal details. A reporter who comments on a closed report opens it again. Closed reports are not kept forever.

**Out of scope.** Planning the work (that happens on GitHub; an issue can link to it), questions the Assistant can answer (Agent), and problems Humans finds by itself (Problems).

What members and handlers do here is in the [feature spec](features/issues-system.md).

## Invariants

- **Issues-1.** An issue is private to its reporter and the people who handle it.
- **Issues-11.** A comment by the reporter on a closed issue opens it again.
- **Issues-12.** A closed issue is deleted 180 days after it was closed, with its comments and screenshot.
- **Issues-2.** Each section says who handles its issues; one that nobody claims goes to Admin.

## Actors & Roles

"Handler" means an Admin, or someone with a role that the issue's section names for its queue.

| Actor | Capabilities |
|-------|--------------|
| Any signed-in human, also before their membership is active | Report an issue with a screenshot. See, comment on and reopen their own |
| Handler | On issues in their queues: see, comment, change status, area and GitHub link, assign, and reply and resolve in one step |
| Admin | A handler's rights on every issue, and the filter by reporter |
| Personal API key, agent tools | What the owner may do. The API can also file an issue for another human |

## Concepts

- **Area**: the part of the app an issue is about. It decides the queue.
- **Queue**: the open issues of one area. A section that wants a queue declares its name and the roles that handle it.
- **Reporter**: the human the issue belongs to.
- **Triage**: the status of an issue nobody has picked up yet.
- **Closed**: Resolved, Won't fix or Duplicate.
- **Thread**: comments and changes in order of time.

## Triggers

None.

## Architecture

**Owning services:** `IssuesService` (every rule, read and write), `IssuesCaller` (who is asking, with their roles), `IssueSectionRouting` (which roles handle which queue)
**Owned tables:** `issues`, `issue_comments`
**Caching:** none; the badge count is read fresh each time.

| Public interface | For |
|---|---|
| `IIssueTriage` | The Backdoor API and the agent tools |
| `IIssueQueueOwner` (in Base) | Sections that declare a queue |

What the code does on purpose, and a change could easily break:

- **The area is stored as plain text, and an unknown one becomes empty** instead of being refused, so queues can come and go without a migration.
- **Two queues carry old names**: `Profiles` belongs to Users and `Legal` to Consent, because stored issues use them.
- **The thread's events come from the audit log.** There is no table for them.
- **`issue_update` applies its changes one by one and stops at the first refusal**; what came before stays.
- **The menu badge counts Triage and Open only**; the admin dashboard also counts work in progress.
- **After a failed save the screenshot is deleted only once the issue is known to be missing.** Erasure works the other way round: files first, so a storage error can be retried.

## Reference

- [Issues feature](features/issues-system.md): what people do here
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
