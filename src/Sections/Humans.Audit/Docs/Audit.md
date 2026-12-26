<!-- freshness:triggers
  src/Sections/Humans.Audit/**
  src/Humans.Base/Audit/**
-->
<!-- freshness:flag-on-change
  Audit log append-only invariant, audit action definitions and registry, and self-persisting semantics — review when AuditLog service/repo/entity changes.
-->

# Audit

## Purpose

Audit keeps the record of who did what, when, and to what. The Board can see what people, admins and automation did to members' records and the association's data, after the fact, without trusting anyone's memory.

**What good looks like.** Every privileged or automated change leaves one row, written after the change saves. Nothing can edit or delete a permanent row, and a temporary row goes only by age or erasure. Any page can show the history of the thing it shows without reading audit itself. Every shown entry names people, never ids.

**Deliberate choices.** Writing is best effort: an audit hiccup never fails the business step. The permanent side is never pruned, under GDPR Articles 30 and 17(3)(b). There are two tables rather than a flag, so the database can refuse every deletion on the permanent one.

**Out of scope.** Google sync history (Google's own log), and deciding anything from audit rows.

## Invariants

### What an entry is

- **Audit-1.** Every audit entry says who acted, either a person or a named automated job.
- **Audit-3.** When an audit write fails, the failure log includes what the entry said.
- **Audit-4.** An audit description can include personal details about the person it concerns.
- **Audit-14.** An audit description names anyone else only by ID, with one exception (Audit-15).
- **Audit-15.** An entry about a permission change found in Google Drive names the email addresses involved.
- **Audit-5.** An audit action is never renamed or removed, so that the old entries that use it can still be read.

### The two sides

- **Audit-6.** Every audit action is declared either permanent or temporary.
- **Audit-17.** Changing an audit action from permanent to temporary, or back, affects only new entries.
- **Audit-7.** A permanent entry is never changed or deleted, by anyone or by any job; the database refuses it.
- **Audit-8.** A temporary audit entry is deleted once it is older than the retention period an Admin sets.
- **Audit-18.** Each deletion of old temporary audit entries is itself audited, with the number of entries deleted.

### Reading

- **Audit-9.** An audit history shows permanent and temporary entries together.
- **Audit-19.** An audit history marks the temporary entries.
- **Audit-10.** A person's audit history includes the entries of every account merged into theirs.
- **Audit-20.** An audit entry keeps the account it was written for, even after that account is merged.

### Personal data

- **Audit-12.** A data export lists every audit entry about the member, and every entry where they acted or were affected.
- **Audit-16.** A data export shows an audit entry's description, except where the member acted on somebody else.
- **Audit-13.** Erasing a person deletes the temporary entries that name them and keeps the permanent ones, as the record of processing (GDPR Articles 30, 17(3)(b) and 5(1)(f)).

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Board, Admin | Read and filter the whole log at `/Audit`; see every action and its side at `/Audit/Actions` |
| Anyone who may open a page with a history | Read that thing's history |
| Admin | Sets the retention period, in Settings |
| Any section or job | Writes entries for changes it has already allowed |

## Negative Access Rules

- Nobody, Admin included, **can** change an entry or delete a permanent one.
- Members **cannot** open the log itself, only histories on pages they may see.
- Nobody **can** delete a temporary entry by hand.

## Concepts

- **Permanent** and **temporary** are the two sides. A temporary entry exists for people to look back at, not as evidence.
- The **subject** is the thing the action was done to. The **target** is a second thing it involved.
- An **action** is declared by the section that writes it, with its side and how it reads in a sentence.

More words are in the [glossary](CONTEXT.md).

## Triggers

- **A privileged or automated change is saved:** its section writes one entry.
- **Every day at 03:45**, a job of Settings deletes the temporary audit entries that are older than the retention period.
- **A person is erased:** their temporary entries go.

## Architecture

**Owning services:** `AuditLogService` (writing, export, erasure), `AuditViewerService` (reading), `AuditActionRegistry`
**Owned tables:** `audit_log_entries`, `audit_log_temporary_entries`
**Caching:** none. The log never stops growing, so filters run in the database.

| Public interface | Used by |
|---|---|
| `IAuditLogService`, `AuditActionDefinition`, `IAuditActionContributor` (in Base) | Every section that writes |
| `<vc:audit-log>` | Every page that shows a history |
| `IAuditViewerService` | Sections that need entries as text or data, such as Agent and Expenses |

What the code does on purpose, and a change could easily break:

- An entry is saved on its own, outside any transaction of the caller. Written before the change, it would describe something that never happened.
- A caller that is neither signed in nor a named job gets an exception, the one case where auditing fails a step.
- The app does not start when two actions share a name, ignoring case, or a name is over 100 characters.
- The actions of a removed section move to `RetiredAuditActions`, or its old entries lose their wording.
- A page needs `@addTagHelper *, Humans.Audit` to show a history. Without it the build passes and the history silently stays away.
- An empty list of ids means no entries, never all entries.
- The two tables cannot become one with a flag: the triggers refuse deletion for a whole table.
- Audit never reads Settings. The retention job passes it the cutoff.
- **Other sections show the history component.** They never read entries to build their own table.

## Reference

- [Audit log](features/audit-log.md): the journeys
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
