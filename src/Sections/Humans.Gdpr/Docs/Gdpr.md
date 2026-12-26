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

### Export

- **Gdpr-1.** A person exports only their own data.
- **Gdpr-14.** Everyone signed in to an account that is not erased or merged away can export their data, ask for deletion and cancel it, also without their names filled in.
- **Gdpr-2.** If any section cannot answer, the export fails and no file is given.
- **Gdpr-16.** When a section leaves out a kind of personal data on purpose, the file says so.
- **Gdpr-3.** An export names all accounts it covers under the [shared personal data rules](../../../../docs/architecture/design-rules.md#personal-data), whichever of them asked.
- **Gdpr-4.** A kind of data that does not exist for the person is left out; an empty list shows as empty.
- **Gdpr-5.** An export is made fresh each time and never kept on the server or in a browser cache.

### Erasure

- **Gdpr-6.** Every kind of personal data in an export is either erased in full or kept for a stated legal reason.
- **Gdpr-7.** The person's identity is erased last, because outside services are reached through it.
- **Gdpr-8.** If a section fails to erase its part, the erasure stops, stays pending, and is tried again the next day.
- **Gdpr-9.** Erasure follows the [shared personal data rules](../../../../docs/architecture/design-rules.md#personal-data).

### Deletion grace period

- **Gdpr-10.** A deletion runs 21 days after the member, or an Admin for them, asks for it, unless a ticket delays it (Gdpr-11).
- **Gdpr-21.** The 21 days keep a deletion within the month GDPR allows (Article 12(3)).
- **Gdpr-15.** Until a deletion runs, the member can cancel it, also when an Admin asked for it.
- **Gdpr-18.** A member stops their deletion only by cancelling it, never by saving their profile.
- **Gdpr-11.** Holding a ticket delays erasure until that event's post-event hold ends (Tickets-35).
- **Gdpr-17.** Holding a ticket never makes an erasure happen sooner.
- **Gdpr-12.** Asking for deletion ends the person's teams and roles at once, and cancelling does not bring them back.
- **Gdpr-13.** After an erasure, imports and sign-ups never bring the person's addresses back.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any signed-in person, also without their names filled in | Downloads their own data, asks for deletion, cancels it |
| Suspended or rejected member | The same, and sees why the account is closed at `/Gdpr/Status` |
| Person waiting for deletion | Lands on `/Gdpr/Deletion`, where they can cancel |
| Admin | Asks for a deletion on a member's behalf, from the member's admin page |

## Negative Access Rules

- Nobody, Admin and Board included, **can** export another person's data; no page here accepts a person's id.
- An erased or merged account **cannot** use anything here except its status page.

## Concepts

- A **contributor** is a section's answer to both questions: what it holds about a person, and how it erases that.
- A **slice** is one named part of an export. The file starts with the time, the account and its merged accounts, and then the slices.
- The **erasure declaration** says for each slice whether it is erased or why it is kept.

## Triggers

- **Download:** a file named `nobodies-data-export-` plus the date. Nothing is stored and nobody is notified.
- **Deletion asked for:** the countdown starts, and the member sees the date and gets it by email.
- **Date reached:** Users' nightly job has every section erase its part, then sends a last email.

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

## Reference

- [Personal data export and erasure](../../../../docs/features/global/gdpr-export.md): the journeys, and what a new section must add
- [Account lifecycle](../../Humans.Users/Docs/features/account-lifecycle.md): what happens between asking and erasing
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which other sections it uses
