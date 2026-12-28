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

**What good looks like.** A signature can never be altered or lost, a member is never asked to sign something they already signed, and a new document version reaches the right people the night it is published.

**Deliberate choices.** Spanish is the binding text and the only one hashed. A new member can use the app before signing. The Consent Admin's verdict is an annotation, not a gate.

**Out of scope.** Deciding who is a member (Governance), suspending for missing consents (Users), the sign-up rejection workflow the queue's Reject triggers (Onboarding), and sending mail (Email).

## Invariants

- **Consent-1.** A signed consent is never changed or deleted, not even when the account is erased.
- **Consent-2.** A signature needs the person's own explicit tick.
- **Consent-3.** A signature is for one version of one document, and records when, from where, and a fingerprint of the exact Spanish text shown.
- **Consent-7.** Everyone signs the Volunteers team's documents, members of another team also that team's, and whoever coordinates a team also the Coordinators team's.
- **Consent-8.** A person must sign the newest version that has taken effect; a signature on an earlier version is not enough.
- **Consent-11.** Only people with a system role have a deadline to sign the Volunteers documents; whoever misses it is suspended until they sign.
- **Consent-12.** Document text comes only from the legal team's repository; nobody types it into Humans.
- **Consent-25.** A legal name that is on the hold list or looks made up is only marked for the reviewer.
- **Consent-26.** The hold list is private: a reviewer learns that a name matches, never what the list says.
- **Consent-43.** The language model that checks names gets the legal names to check and nothing else.
- **Consent-16.** When a new version is published, everyone who still has to sign it is told.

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

## Concepts

- A **legal document** is a named document owned by a team, with its text in a folder of the legal team's repository.
- A **version** is one revision of it, with the day it takes effect, its translations and a short summary of what changed.
- A **consent record** is one person's signature on one version.
- The **review** is the Consent Admin's note on a new member: pending, cleared, flagged or rejected.
- The **hold list** is the names an Admin wants a reviewer to look at twice. The **name check** page lists every active person with a mark, cleared or not.
- An **AI hint** is a mark by the model. It is the weakest kind, and shows only where the hold list and the patterns say nothing.
- The **statutes** and the agent chat terms at `/Legal` are read straight from the repository. Nobody signs them here.

## Triggers

None.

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
