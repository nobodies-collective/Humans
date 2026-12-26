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

- **Consent-1.** A consent record can never be changed or deleted, not even directly in the database.
- **Consent-2.** A signature needs the person's own explicit tick, and their burner and legal names filled in.
- **Consent-3.** A signature belongs to one version of one document.
- **Consent-33.** A signature records when it was made, from which network address and browser, and a fingerprint of the exact Spanish text shown.
- **Consent-4.** A document whose Spanish text is missing or blank cannot be signed.
- **Consent-5.** A person signs a version once; a signature under any account merged into theirs counts.
- **Consent-6.** After a merge, old signatures stay under the account that made them.
- **Consent-34.** After a merge, new signatures go to the surviving account.

### What a person must sign

- **Consent-7.** Everyone must sign the Volunteers team's documents.
- **Consent-35.** Coordinators must also sign the Coordinators team's documents.
- **Consent-36.** Members of any other team must sign that team's documents.
- **Consent-8.** The version a person must sign is the newest one that has taken effect, so a future version counts only from its effective date.
- **Consent-9.** A new required version makes signatures on earlier versions insufficient.
- **Consent-10.** The deadline for a version is the day it takes effect plus the document's grace period.
- **Consent-11.** Only people with a system role, such as Board or Tickets Admin, have a deadline for signing the Volunteers documents.
- **Consent-32.** Reminder emails about signing go only to people who have a deadline (Consent-11).
- **Consent-30.** Somebody who misses their deadline for signing (Consent-11) is suspended until they sign.
- **Consent-31.** Somebody without a system role is never suspended for not signing.

### Documents

- **Consent-12.** Published text comes only from the configured GitHub repository and branch; nobody types it into Humans.
- **Consent-13.** A new version of a document appears only when its Spanish file changes, and never when that file is missing or empty.
- **Consent-14.** A document belongs to an existing team.
- **Consent-37.** Archiving a document keeps its versions and signatures.
- **Consent-15.** Every change to a document and every published version is audited, under the administrator who made it or as the scheduled sync.

### Messages

- **Consent-16.** A person gets one email per sync, listing only documents they still have to sign.
- **Consent-17.** A consent reminder lists only the Volunteers documents the person has not signed.
- **Consent-38.** A consent reminder is not repeated within the cooldown, even if the person's accounts are merged in between.

### The Consent Admin's review

- **Consent-18.** The review queue holds everyone who is flagged and every active member who is not cleared yet, whether or not they have signed everything.
- **Consent-39.** Rejected people, test accounts and system accounts never appear in the review queue.
- **Consent-19.** Clearing or flagging a signup, unlike rejecting it, leaves app access and team membership as they were.
- **Consent-20.** Somebody who was rejected cannot be cleared afterwards.
- **Consent-29.** A rejected person cannot be rejected again, except to finish a rejection that stopped halfway (Onboarding-18).
- **Consent-21.** Every verdict is audited with the reviewer's name.
- **Consent-25.** A legal name that matches the hold list or a fake-name pattern is marked for the reviewer, with the reason.
- **Consent-40.** A mark on a name never clears, flags, rejects or contacts anyone.
- **Consent-26.** Only an Admin sees or changes the hold list.
- **Consent-41.** A reviewer learns that a name matches the hold list, never what the list says.
- **Consent-42.** The audit log records a change to the hold list, but not the name that was added or removed.
- **Consent-27.** Once a week, Claude Haiku marks for the reviewer which new or changed legal names of active people look made up.
- **Consent-43.** Claude Haiku gets the legal names to check and nothing else.
- **Consent-44.** No legal name is sent to Claude Haiku until an Admin starts the first run of the name check.
- **Consent-45.** The first run of the name check covers every active person.
- **Consent-28.** Claude Haiku is never asked twice about the same name of the same person once it has answered.
- **Consent-46.** A mark by Claude Haiku disappears when the person's name changes.

### Personal data

- **Consent-22.** Signatures survive the erasure of an account, as proof that the consent was given (GDPR Articles 7(1) and 17(3)(e)).
- **Consent-23.** When an account is erased, its review keeps the verdict, the dates and the reviewer, but not the notes or the rejection reason.
- **Consent-47.** Erasing an account deletes the reminder stamp, Claude Haiku's answer about the name, and any hold-list entry of two or more words that matches the person's legal name.
- **Consent-24.** A personal data export includes the person's signatures, review, reminder dates and Claude Haiku's answer about the name.
- **Consent-48.** A personal data export includes every hold-list entry, with its note, that erasing the person would delete.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone, signed in or not | Read the statutes and the agent chat terms at `/Legal` |
| Any signed-in person, before they are active too | See, read and sign their own documents at `/Consent`; see their signatures at `/Consent/MyData` |
| Rejected member | Reads the reason on their account status page |
| Consent Admin | Reads the review queue; clears, flags and rejects |
| Users Admin | Sees a member's review on the member's admin page |
| Board, Admin | Everything above, and manages the legal documents |
| Admin | Keeps the hold list |

## Negative Access Rules

- Nobody, Admin included, **can** change or delete a signature.
- A member **cannot** see or sign another person's documents.
- A member **cannot** manage documents.
- A member **cannot** open the review queue.
- A Consent Admin **cannot** manage documents.
- A Consent Admin or the Board **cannot** open the hold list.
- A Shifts Admin **cannot** open the review queue.
- A Users Admin **cannot** open the review queue.

## Concepts

- A **legal document** is a named document owned by a team, with its text in a folder of the legal team's repository.
- A **version** is one revision of it, with the day it takes effect, its translations and a short summary of what changed.
- A **consent record** is one person's signature on one version.
- The **review** is the Consent Admin's note on a new member: pending, cleared, flagged or rejected.
- The **hold list** is the names an Admin wants a reviewer to look at twice. The **name check** page lists every active person with a mark, cleared or not.
- An **AI hint** is a mark by the model. It is the weakest kind, and shows only where the hold list and the patterns say nothing.
- The **statutes** and the agent chat terms at `/Legal` are read straight from the repository. Nobody signs them here.

## Triggers

- **Every night at 04:00** the document sync publishes new versions.
- **A new version found by the nightly sync** sends the members of a required document's team a notice.
- **A nightly sync that finds new versions** sends each member of a required document's team one email in all, for what they still owe.
- **Syncing one document by hand** sends the notice about a new version but no email.
- **Signing a version** closes the person's notices about that version.
- **Signing the last Volunteers document** sets the person's review to pending.
- **Every night at 04:05** people near or past their consent deadline get an email.
- **Every night at 04:30** a job of the Users section suspends people who are past their consent deadline.
- **Every Monday at 05:00** new and changed legal names go to Claude Haiku in batches of 100.
- **A name that got no answer from Claude Haiku** is asked about again the next week.
- **A name check that leaves names without an answer** shows as a failed job.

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
