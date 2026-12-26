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

"Handler" means an Admin, or someone with a role that the issue's section names for its queue.

### Who sees an issue

- **Issues-1.** A member who is not a handler sees only the issues they reported.
- **Issues-19.** A handler sees every issue in their queues, and the issues they reported.
- **Issues-20.** An Admin sees every issue.
- **Issues-2.** An issue whose area no section claims, or that has no area, is handled by Admin only.
- **Issues-3.** Give the same answer when an issue is private and when it does not exist.
- **Issues-4.** A screenshot is shown only to people who may see its issue, never through a direct file address.
- **Issues-5.** An API key or agent tool sees and does exactly what its owner may.

### Who changes an issue

- **Issues-6.** Only a handler can change the status, area, assignee or GitHub link of an issue.
- **Issues-7.** A handler may move an issue out of their own queue.
- **Issues-21.** The area of a closed issue cannot change.
- **Issues-8.** An issue can be assigned only to an active member who can handle its queue.
- **Issues-22.** When an issue moves to a queue that its assignee cannot handle, the assignment is cleared.
- **Issues-9.** Every issue belongs to a known human, also when somebody else files it for them.

### Lifecycle

- **Issues-10.** A new issue starts in Triage.
- **Issues-23.** A handler may set any status on an issue at any time.
- **Issues-11.** A comment by the reporter on a closed issue opens it again.
- **Issues-12.** A closed issue is deleted 180 days after it was closed, with its comments and screenshot.

### Input

- **Issues-13.** A screenshot must be a JPEG, PNG or WebP file of at most 10 MB, and any other file is refused with a reason.
- **Issues-14.** An issue cannot be reported without a category.
- **Issues-18.** An issue always has a status.

### Personal data

- **Issues-15.** A data export holds the issues the member reported, with their full threads and saved browser details.
- **Issues-24.** From issues that others reported, a data export holds only the member's own comments.
- **Issues-16.** Erasing a member deletes the issues they reported, with comments and screenshots.
- **Issues-25.** The comments of an erased member on other people's issues stay, without the member's name.
- **Issues-17.** A merge moves reports, assignments and comments to the surviving account.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in human, also before their membership is active | Report an issue with a screenshot. See, comment on and reopen their own |
| Handler | On issues in their queues: see, comment, change status, area and GitHub link, assign, and reply and resolve in one step |
| Admin | A handler's rights on every issue, and the filter by reporter |
| Personal API key, agent tools | What the owner may do. The API can also file an issue for another human |

## Negative Access Rules

- A handler **cannot** see issues of another queue, unless they reported them.
- A reporter **cannot** change the status, area, assignee or GitHub link of their own report, or be assigned to it for being its reporter.
- A handler of the old queue **cannot** follow an issue after moving it, unless they also handle the new queue.

## Concepts

- **Area**: the part of the app an issue is about. It decides the queue.
- **Queue**: the open issues of one area. A section that wants a queue declares its name and the roles that handle it.
- **Reporter**: the human the issue belongs to.
- **Triage**: the status of an issue nobody has picked up yet.
- **Closed**: Resolved, Won't fix or Duplicate.
- **Thread**: comments and changes in order of time.

## Triggers

- **A handler's comment** emails the reporter in the reporter's own language.
- **A reporter's comment** sends no email.
- **A reporter's comment** moves the issue up in the waiting work of its handlers.
- **Assigning an issue to somebody else** alerts them.
- **Reassigning, moving or closing an issue** takes away the alert about its assignment.
- **Closing** an issue tells its reporter, unless they closed it themselves.
- **An open issue without an assignee** is waiting work for everyone with a role that handles its queue.
- **An open issue with an assignee** is waiting work only for that person.
- **Changing the status, area, assignee or GitHub link** of an issue writes an audit entry.
- **Filing an issue through the API** writes an audit entry, because the filer may not be the reporter.
- **Filing an issue in the app, or commenting on one,** writes no audit entry.
- **Every day at 05:00 UTC** expired closed issues are deleted.
- **A failed email or alert** never undoes the comment or change.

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
