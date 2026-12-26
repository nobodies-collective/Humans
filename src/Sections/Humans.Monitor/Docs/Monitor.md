<!-- freshness:triggers
  src/Sections/Humans.Monitor/**
  src/Humans.Web/Authorization/AuthorizationPolicyExtensions.cs
  src/Sections/Humans.Audit/Views/Audit/_Content.cshtml
  src/Humans.Web/Program.cs
-->
<!-- freshness:flag-on-change
  Monitor's reference set is its whole reason to exist — review the dependency list when any ProjectReference is added.
-->

# Monitor

## Purpose

Monitor watches the Google Drive folders Humans manages and notices when somebody changes who may open them outside Humans. It writes each change to the audit log.

**What good looks like.** When someone shares a team folder with an outsider, Board can read the same day who did it, on which folder and for whom. When nothing shows up, that means nothing happened, not that the check was broken.

**Deliberate choices.** Monitor reports and never undoes: Google may have been changed for a good reason, and a person should decide. It would rather check the same hours twice than miss any.

**Out of scope.** Giving and taking away access, and the members of Google Groups (Google), and showing and filtering the log (Audit).

What operators do here is in the [feature spec](features/drive-activity-monitoring.md).

## Invariants

- **Monitor-1.** Every permission change that someone other than Humans makes to a managed Drive folder is logged with the folder, who made the change and what changed.
- **Monitor-2.** A change made by Humans itself is never reported.
- **Monitor-3.** Each check of the managed Drive folders starts where the last complete check ended, and a check that could not read every folder is not complete.
- **Monitor-4.** Changes found by an incomplete check are still recorded.
- **Monitor-5.** A check that could read no folder at all counts as failed, never as "nothing found".

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Admin | Start a check from the audit log |
| Board, Admin | Read what was found, in the audit log |

## Negative Access Rules

- The Board **cannot** start a check.
- Nobody but Board and Admin **can** read what a check found.
- A member without an admin role **cannot** start a check.

## Concepts

- **Anomalous permission change**: access given or taken away on a managed folder by anyone but Humans' own Google account, which is called the service account.
- **Managed folder**: an active Drive folder linked to a team. Single files and Groups are not checked.

## Triggers

- **Every hour**, and when an Admin asks, the managed Drive folders are checked for permission changes.
- **Each change found** writes an audit entry, which can hold the email addresses of the people involved, also of people outside the association.

## Architecture

**Owning services:** `DriveActivityMonitorService` (the check)
**Owned tables:** None: orchestrator over Google, Users, Settings and Audit. The time of the last complete check is the setting `DriveActivityMonitor:LastRunAt`.
**Caching:** none.

Monitor has no public interface.

What the code does on purpose, and a change could easily break:

- **Google often names a person only as `people/{id}`.** Monitor asks Google's directory first, then compares Google sign-ins in Users, and otherwise keeps the raw id. The service account can appear that way too.
- **The first check looks back 24 hours.** Anything older is never seen.
- **An incomplete check is repeated in full**, so its changes can appear in the log twice.
- **Without Google credentials the hourly check is skipped and the point in time does not move**, so nothing is missed once they are there.
- **The point in time is saved before the audit entries**, and from there on a shutdown does not stop the check; otherwise changes could be lost.

## Reference

- [Drive activity monitoring](features/drive-activity-monitoring.md): what operators do here
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): what the check reads from other sections
