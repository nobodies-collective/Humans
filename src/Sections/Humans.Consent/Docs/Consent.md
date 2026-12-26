<!-- freshness:triggers
  src/Sections/Humans.Consent/**
  src/Sections/Humans.Onboarding/**
  src/Sections/Humans.Teams/Services/SystemTeamSyncJob.cs
-->
<!-- freshness:flag-on-change
  Signatures are permanent and append-only, Spanish is the binding text, who must sign what and by when, and the Consent Admin's review annotates without gating: review when Consent's services, entities or controllers change.
-->

# Consent

## Purpose

Consent is where the association proves, to a regulator or a court, that every member agreed to the current text of every document that applies to them. It keeps the legal documents in step with the legal team's GitHub repository, shows each member what they still owe, records each signature as a permanent tamper-proof entry, and reminds members before a deadline lapses. It also stores the Consent Admin's verdict on each new member (cleared, flagged, rejected with a reason).

**What good looks like.** A signature can never be altered or lost, a member is never asked to sign something they already signed (including under a merged account), and a new document version reaches the right people the night it is published.

**Deliberate choices.** Spanish is the binding text and the only one hashed. A new member can use the app before signing. Somebody with a system role who misses the deadline is suspended until they sign (Consent-30). Signing puts nobody in a team by itself: the system-team sync does that. The Consent Admin's verdict is an annotation, not a gate.

**Out of scope.** Deciding who is a member (Governance), suspending for missing consents (Users), the sign-up rejection workflow the queue's Reject triggers (Onboarding), and sending mail (Email).

## Invariants

### Signatures

- **Consent-1.** A consent record is never changed or deleted, and the database itself refuses both.
- **Consent-2.** A signature needs the person's own explicit tick, and their burner and legal names filled in.
- **Consent-3.** A signature belongs to one version of one document and records when, from which address and browser, and a fingerprint of the exact Spanish text shown.
- **Consent-4.** A document whose Spanish text is missing or blank cannot be signed.
- **Consent-5.** A person signs a version once; a signature under any account merged into theirs counts.
- **Consent-6.** After a merge, old signatures stay under the account that made them, and new ones go to the surviving account.

### What a person must sign

- **Consent-7.** Everyone must sign the Volunteers team's documents. Coordinators must also sign the Coordinators team's documents. Other teams' documents apply to their own members.
- **Consent-8.** Sign the newest version that has taken effect. A future version starts counting on its effective date.
- **Consent-9.** A new required version makes signatures on earlier versions insufficient.
- **Consent-10.** The deadline for a version is the day it takes effect plus the document's grace period.
- **Consent-11.** Only the Volunteers documents have a deadline for signing, and only for people with a system role, such as Board or Tickets Admin.
- **Consent-32.** Reminder emails about signing go only to people who have a deadline (Consent-11).
- **Consent-30.** Somebody who misses their deadline for signing (Consent-11) is suspended until they sign.
- **Consent-31.** Somebody without a system role is never suspended for not signing.

### Documents

- **Consent-12.** Published text comes only from the configured GitHub repository and branch; nobody types it into Humans.
- **Consent-13.** A new version appears only when the Spanish file changes, and never when that file is missing or empty.
- **Consent-14.** A document belongs to an existing team, and archiving it keeps its versions and signatures.
- **Consent-15.** Every change to a document and every published version is audited, under the administrator who made it or as the scheduled sync.

### Messages

- **Consent-16.** A person gets one email per sync, listing only documents they still have to sign.
- **Consent-17.** A reminder lists only the person's unsigned Volunteers documents and is not repeated within the cooldown, which a merge does not restart.

### The Consent Admin's review

- **Consent-18.** The review queue holds every active member who is not cleared yet, whether or not they have signed everything, and everyone flagged; rejected, test and system accounts never appear.
- **Consent-19.** Clearing or flagging a signup leaves app access and team membership as they were. Rejection changes them.
- **Consent-20.** Somebody who was rejected cannot be cleared afterwards.
- **Consent-29.** A rejected person cannot be rejected again, except to finish a rejection that stopped halfway (Onboarding-18).
- **Consent-21.** Every verdict is audited with the reviewer's name.
- **Consent-25.** A legal name that matches the hold list or a fake-name pattern is marked for the reviewer, with the reason. No mark clears, flags or rejects anyone, or contacts them.
- **Consent-26.** Only an Admin sees or changes the hold list. A reviewer learns that a name matches, never what the list says, and the audit log records a change without the name.
- **Consent-27.** Once a week Claude Haiku is asked which new or changed legal names of active people look made up. It gets the names and nothing else, and its answer is a mark for the reviewer. Nothing is sent until an Admin starts the first run, which covers every active person.
- **Consent-28.** The same name of a person is not asked about twice, and a mark by the model disappears when the name changes.

### Personal data

- **Consent-22.** Signatures survive the erasure of an account, as proof that the consent was given (GDPR Articles 7(1) and 17(3)(e)).
- **Consent-23.** Erasing an account blanks the review's notes and rejection reason, keeps its verdict, dates and reviewer, and deletes the reminder stamp, the model's answer about the name and any hold-list entry of two or more words that matches the person's legal name.
- **Consent-24.** A personal data export includes the person’s signatures, review and reminder dates, the model's answer about the name, and any hold-list entry, with its note, that the erasure would delete.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone, signed in or not | Read the statutes and the agent chat terms at `/Legal` |
| Anyone signed in with their names filled in, also while suspended, rejected or waiting for deletion | See, read and sign their own documents at `/Consent`; see their signatures at `/Consent/MyData` |
| Rejected member | Reads the reason on their account status page |
| Consent Admin | Reads the review queue; clears, flags and rejects |
| Users Admin | Sees a member's review on the member's admin page |
| Board, Admin | Everything above, and manages the legal documents |
| Admin | Keeps the hold list |

## Negative Access Rules

- Nobody, Admin included, **can** change or delete a signature.
- A member **cannot** see or sign another person's documents.
- A member **cannot** manage documents or open the review queue.
- A Consent Admin **cannot** manage documents.
- A Consent Admin or the Board **cannot** open the hold list.
- A Shifts Admin **cannot** open the review queue.
- A Users Admin **cannot** open the review queue; they reject a signup from the member's admin page.

## Concepts

- A **legal document** is a named document owned by a team, with its text in a folder of the legal team's repository.
- A **version** is one revision of it, with the day it takes effect, its translations and a short summary of what changed.
- A **consent record** is one person's signature on one version.
- The **review** is the Consent Admin's note on a new member: pending, cleared, flagged or rejected.
- The **hold list** is the names an Admin wants a reviewer to look at twice. The **name check** page lists every active person with a mark, cleared or not.
- An **AI hint** is a mark by the model. It is the weakest kind, and shows only where the hold list and the patterns say nothing.
- The **statutes** and the agent chat terms at `/Legal` are read straight from the repository. Nobody signs them here.

## Triggers

- **Nightly document sync (04:00):** new versions are published; members of a required document's team get a notice, and one email for what they still owe. Syncing one document by hand sends the notice but no email.
- **Signing a version:** its notices close.
- **Signing the last Volunteers document:** a suspension for missing consents is lifted, and the review becomes pending. The next team sync adds the person to Volunteers.
- **Nightly reminder (04:05):** people near or past the deadline get an email.
- **Nightly suspension (04:30, Users):** people past the deadline are suspended.
- **Weekly name check (Monday 05:00):** does nothing until an Admin has pressed "Run the first AI check" on Name check. Then new and changed legal names go to Claude Haiku in batches of 100. Names that got no answer are asked again the next week, and the job shows as failed.
- **Rejecting from the queue:** Onboarding closes the account's access and tells the person.

## Architecture

**Owning services:** `ConsentService`, `LegalDocumentSyncService`, `LegalDocumentSyncRunner`, `ConsentReviewService`, `ConsentReviewQueueService`, `ConsentReminderService`, `HoldListService`, `NameCheckService`, `LegalDocumentService`
**Owned tables:** `consent_legal_documents`, `consent_document_versions`, `consent_records`, `consent_reviews`, `consent_reminders`, `consent_hold_names`, `consent_name_checks`
**Caching:** the documents in force and each person's signed versions are kept in memory; the statutes for one hour.

| Public interface | Used by |
|---|---|
| `IConsentService` | Everyone who asks what a person has signed or still owes, and the review |
| `IConsentWrite` | Onboarding, to record a rejection or a pending review |
| `IConsentSubmission` | Development, to sign for test personas |
| `ILegalDocumentService` | Governance's statutes page |

What the code does on purpose, and a change could easily break:

- `ConsentService` never calls Onboarding. The controller reports a signature after it is saved, or the two sections would depend on each other in a circle.
- A version's text and its fingerprint in the repository come from the same fetch, so the text can never belong to another commit.
- A version stays marked until its emails went out, so a failed run sends the rest the next night and no one twice.
- The reminder job runs before the suspension job, so nobody is suspended without the last reminder.
- The issue queue is still called `Legal`, because stored issues carry that name.
- `ConsentReviewNeeded` stays declared although nothing sends it: stored notices still use it.

## Reference

- [Legal documents and consent](features/legal-documents-consent.md): the journeys
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
