<!-- freshness:triggers
  src/Sections/Humans.Gdpr/**
  src/Humans.Base/Gdpr/**
  src/Sections/Humans.Users/Services/AccountDeletionService.cs
-->
<!-- freshness:flag-on-change
  The fan-out contract (IUserDataContributor / UserDataSlice) and the failure rules the orchestrator enforces — never swallow a contributor exception, never accept a duplicate export section name, log an error for an exported section with no erasure declaration, never leave an erasure section behind silently — review whenever the Contracts/ folder, src/Humans.Base/Gdpr/ or GdprService changes.
-->

# Gdpr

## Purpose

Gdpr lets people use their rights over their own data: get a copy of everything Humans holds about them, and have it erased. Both work the same way. Every section answers for the data it keeps, and Gdpr asks them all and joins the answers.

**What good looks like.** A member downloads one file that holds everything or says what is missing, or is told plainly that it failed. A member who asks to be erased can change their mind for a while, and after that nothing personal is left except what the law makes the association keep, with the reason stated.

**Deliberate choices.** There is no list of what an export contains: each section adds its own part, so the file grows with the app. A failed export is better than one with a silent gap. Nobody can export another person's data, Admin included.

**Out of scope.** When an account may be deleted, ticket holds, merges and the final email (Users); the signed documents and the My Data page (Consent); what each section keeps and why (that section).

## Invariants

- **Gdpr-1.** Everyone signed in can export their own data and ask for their account to be deleted.
- **Gdpr-2.** If any section cannot answer, the export fails and no file is given.
- **Gdpr-6.** Every kind of personal data in an export is either erased in full or kept for a stated legal reason.
- **Gdpr-22.** Erasing a person keeps accounting records, names and IBANs included: the law requires six years (Código de Comercio art. 30).
- **Gdpr-10.** A deletion runs 21 days after it is asked for, unless the member cancels it.
- **Gdpr-11.** Holding a ticket delays the erasure until that event's post-event hold ends.
- **Gdpr-12.** Asking for deletion ends the person's teams and roles at once, and cancelling does not bring them back.
- **Gdpr-23.** Each section exports and erases its own data; Gdpr asks them all and joins the answers.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in person with their names filled in | Downloads their own data, asks for deletion, cancels it |
| Suspended or rejected member | The same, and sees why the account is closed at `/Gdpr/Status` |
| Person waiting for deletion | Lands on `/Gdpr/Deletion`, where they can cancel |
| Admin | Asks for a deletion on a member's behalf, from the member's admin page |

## Concepts

- A **contributor** is a section's answer to both questions: what it holds about a person, and how it erases that.
- A **slice** is one named part of an export. The file starts with the time, the account and its merged accounts, and then the slices.
- The **erasure declaration** says for each slice whether it is erased or why it is kept.

## Triggers

None.

## Architecture

**Owning services:** `GdprService`
**Owned tables:** none
**Caching:** none, because a stored export would be a privacy risk

| Route | Does |
|-------|------|
| `GET /Gdpr/DownloadData` | Download, from My Data |
| `POST /Gdpr/RequestDeletion` | Ask for deletion, from My Data |
| `GET /Gdpr/Deletion`, `POST /Gdpr/Deletion/Cancel` | The pending deletion, and cancelling it |
| `GET /Gdpr/Status` | Why an account is closed |
| `/Gdpr/Guest/DownloadData`, `/RequestDeletion`, `/CancelDeletion` | The same actions from the guest dashboard, for active accounts only |

| Public interface | Used by |
|---|---|
| `IGdprService` | Users, to erase an account |
| `IUserDataContributor`, `UserDataSlice` (in Base) | Every section that holds personal data |
| `DeletionGracePeriod` (in Base) | Users and the pages that name the period; the only place the number is written in code |

What the code does on purpose, and a change could easily break:

- A section that holds personal data but never adds a contributor is noticed by nobody: the tests check only contributors that exist.
- Two slices with the same name fail the export. The last one does not win.
- A slice without an erasure declaration is logged as an error, but the download still succeeds.
- A declaration may not depend on data or time: a test reads it without starting the section.
- An erasure is repeated from the start after a failure, so each section's part must be safe to run twice.
- A contributor gets the surviving account's id, and reads the merged accounts itself. Email cannot, so it gets the ids handed to it.
- `MembershipRequiredFilter` finds the status and deletion pages by the name `UserController`.
- **A person's identity is erased last**, because outside services are reached through it.

## Reference

- [Personal data export and erasure](../../../../docs/features/global/gdpr-export.md): the journeys, and what a new section must add
- [Account lifecycle](../../Humans.Users/Docs/features/account-lifecycle.md): what happens between asking and erasing
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which other sections it uses
