<!-- freshness:triggers
  src/Sections/Humans.Surveys/**
-->
<!-- freshness:flag-on-change
  Anonymity encoding (Identified/CompletionTracked/Anonymous), the no-completion-timestamp rule, server-side branching, idempotent invite ledger, and the no-cross-section-nav FK style — review when Survey service/entities/configs/controllers change.
-->

# Surveys

## Purpose

Surveys asks members and the public questions, and gives the association answers it can trust. It also runs binding votes of the Asociados.

**What good looks like.** Any member can write a survey, and it goes out once a Surveys Admin has looked at it. People answer on a phone, in their own language, without needing help. They know before they start whether their name goes with the answer, and that promise holds afterwards, even against an Admin. Results are ready to read when the survey closes.

**Deliberate choices.** We run surveys ourselves, so members' answers never go to an outside survey company. The respondent chooses how they are represented where the survey allows it. We would rather lose a fact, such as when somebody finished, than keep something that could give away who wrote what. Writing a survey is open to every member; only a Surveys Admin decides that it goes out.

**Out of scope.** Recorded votes where each Asociado's choice is known, which are assembly votes in Governance, and Board votes on applications. Results are for reading and export; deeper analysis happens elsewhere.

## Invariants

### Privacy

- **Surveys-1.** Only an Identified answer is linked to the person who gave it.

  | Tier | Answer names the person | Records that they answered | Can be resumed | Personal data (GDPR export, drill-down, API) |
  |------|------|------|------|------|
  | **Identified** | yes | yes | yes | yes |
  | **CompletionTracked** | no | yes | no | no |
  | **Anonymous** | no | no | no | no |

- **Surveys-2.** For a CompletionTracked answer, the system never records when that person finished, or when they started through the public link, because either time could be matched to the unlinked answer.
- **Surveys-3.** Where a respondent may choose a tier, Identified is preselected and a start without a valid choice is refused.
- **Surveys-4.** Where a respondent has no choice, the tier is fixed: CompletionTracked for an Asociado vote, Identified when the survey does not allow anonymous answers, and Anonymous for a signed-out visitor on the public link.
- **Surveys-5.** Submitting as CompletionTracked deletes the person's unfinished Identified draft for that survey.
- **Surveys-6.** An invitation link answers as the invited person, whoever is signed in, so every invitation and reminder email asks them not to forward it.
- **Surveys-7.** A tracked session on the public link (Identified or CompletionTracked) ends when the person signs out or switches account, before any of their answers are shown.
- **Surveys-8.** Written answers and comments in the results carry no name, except in the drill-down of Identified respondents.
- **Surveys-9.** The wording check sends the language model the survey's own text and audience facts as counts and categories, never answers, user IDs or names taken from accounts.

### Asociado votes

- **Surveys-10.** An Asociado vote invites only Asociados, and every ballot is CompletionTracked.
- **Surveys-11.** Only a current Asociado with an active account may vote, checked on entry, on every page and at submission; the Consent Admin's review does not affect this.
- **Surveys-12.** An account that was merged into another cannot vote, so one Asociado never holds two ballots.
- **Surveys-13.** Until an Asociado vote is Closed, nobody, Admins included, can see or export anything derived from its answers; participation counts stay visible.
- **Surveys-14.** After an Asociado vote closes, its ballots are shown and exported without name, account or time, and not in the order they were submitted.
- **Surveys-15.** An Asociado vote's questions, audience and settings can change only while it is a Draft, except for the availability of ranked options (Surveys-18).
- **Surveys-16.** A closed Asociado vote cannot be reopened.

### Ranked questions

- **Surveys-17.** In any survey, ranked questions cannot be added or removed, and their options, option order and settings cannot change, once any answer has been saved, drafts included.
- **Surveys-18.** After a survey closes, a Surveys Admin or Admin may mark ranked options unavailable and undo it; this changes the count, never a stored ballot, and the results show both the original and the available-only outcome.

### Answering

- **Surveys-19.** A person can submit at most one Identified or CompletionTracked answer per survey, counting every account merged into theirs; Anonymous answers can be repeated.
- **Surveys-20.** A survey can be answered only while it is Open and inside its opening and closing dates.
- **Surveys-21.** An Open survey whose closing date has passed is Closed everywhere: lists, results, sending and answering.
- **Surveys-22.** When a survey allows anonymous answers, anyone with its public link can answer; otherwise the link needs sign-in and a place in the survey's current audience, or only sign-in when it has no audience, checked again on every page.
- **Surveys-23.** A question hidden by its show-if condition is never required, and any answer to it is discarded at submission.
- **Surveys-24.** A show-if condition can only depend on an earlier question and on options that question still has, and never on a Grid, Information or ranked question.
- **Surveys-25.** A text answer over 4,000 characters, a rating outside the range, or more than one pick on a single-choice question goes back to the respondent to correct; it is never cut short or saved.
- **Surveys-26.** A survey with no question to show the respondent says so; it never reports itself as completed.
- **Surveys-27.** A survey cannot be saved with a question nobody could answer: every question except Information needs a prompt, a choice question at least one option, and a ranked question at least two.
- **Surveys-28.** Changing a text in the survey's default language removes its translations, so no translation describes old wording.

### Approval and sending

- **Surveys-29.** A submitted survey leaves the approval queue only when a Surveys Admin or Admin approves it, which opens it and sends the invitations, or rejects it back to Draft with a written reason.
- **Surveys-30.** A survey whose audience is empty or incomplete cannot be approved; it stays in the queue.
- **Surveys-31.** The wording check is advice: neither its findings nor its failure stops a survey from being submitted, opened or approved.
- **Surveys-32.** Sending again invites only people who have not been invited and have not completed the survey, counting every account merged into theirs, and never withdraws an earlier invitation.
- **Surveys-33.** Invitations and reminders are not marketing: a marketing opt-out does not stop them.
- **Surveys-34.** Each invited person gets at most one reminder, at least 7 days after their invitation, and only while they have not completed the survey and it can still be answered; an invitation held by a merged-away account gets none.
- **Surveys-35.** The All active members and Shift participants audiences include only active accounts, never suspended, rejected, incomplete, merged or deleted ones, or ones awaiting deletion; the Consent Admin's review does not affect this.
- **Surveys-36.** Previewing a survey or its invitation email works in any status and creates no invitation, answer or participation count.
- **Surveys-37.** The response rate is completed invitations divided by sent invitations; Anonymous answers and people who only used the public link do not count towards it.

## Actors & Roles

A survey has somebody who runs it: its maker, or, when it was made for a work group, that group's coordinators.

| Actor | Capabilities |
|-------|--------------|
| Any member | Make a survey for themselves or for a work group they coordinate |
| Maker of a survey for no group | Edit, preview and submit it while it is a Draft; read and export the results once it is Closed |
| Work group coordinator | The same, for every survey of their group, whoever made it, also after the group is finished |
| Work group member | Preview the group's surveys; read the results, with names, once Closed |
| Surveys Admin, Admin | Edit every survey in any status; approve, reject, open, close, send and reopen it; mark ranked options unavailable; read and export results at any time. They submit a work group's Draft, but leave a Draft made for no group to its maker |
| Board | Read every survey, the approval queue, the recipients and the results, with names |
| Any member, when the maker shares the results | See the totals once Closed, without names, written answers or comments |
| Invited person | Answer through their own link, without signing in; continue an unfinished Identified answer |
| Visitor on the public link | Signed out: answer as Anonymous. Signed in: choose how they are represented |
| Integration with a personal key | Read surveys and results within what the key's owner may read; export only where that person may export |

An Asociado vote stays sealed for all of them until it closes (Surveys-13).

## Negative Access Rules

- A member **cannot** see or open somebody else's survey unless their work group owns it, except for shared totals.
- The maker of a survey for a work group **cannot** reach it as its maker, only through their place in the group.
- A maker or coordinator **cannot** see the results before the survey closes, open it, or send it.
- Work group members **cannot** make, edit, submit or export the group's surveys.
- Board **cannot** change, approve or export a survey it does not run.
- A coordinator **cannot** take a survey out of its work group, or move it to a group they do not coordinate; a Surveys Admin or Admin can.
- Results, exports and the machine API **cannot** show who gave a CompletionTracked or Anonymous answer, or any ballot in an Asociado vote.
- A submitted answer **cannot** appear in the audit log, because its time and actor would name the respondent.
- The wording check **cannot** be opened by somebody who could not submit, open or approve that survey at that moment, and only somebody who may edit it can accept a rewrite.
- The Logged in since audience **cannot** include suspended, rejected, merged or deleted accounts, or ones awaiting deletion. People who have not finished joining are included.

## Concepts

- **Tier**: how an answer relates to the person (Surveys-1).
- **Invitation**: a person's place in a survey: whether they were invited, started and finished. It never holds an answer. A signed-in person who answers through the public link gets one too, unless they answer as Anonymous.
- **Public link**: an address anyone can be given, at `/Survey/{slug}`.
- **Asociado vote**: a survey whose result binds; it follows its own rules.
- **Shared results**: a setting, made while the survey is a Draft, that lets members see the totals.
- **Wording check**: advice from a language model on the text, shown before a survey goes out.

## Triggers

- **Sending**, or approving a submitted survey, emails each new person in their own language. The Admin is told how many could not be queued.
- **Every morning** the one reminder goes to whoever is due it.
- **An open invitation** shows among a member's things to do on Home until they complete the survey or it can no longer be answered.
- **An Anonymous answer** leaves the invitation open, so that person may still get the reminder and see the entry on Home.
- **Changing, submitting, approving, rejecting, opening, closing, sending, reminding and exporting** are audited. Answering is not.
- **A data export** holds a member's Identified answers, including saved drafts marked as not submitted, the surveys they made with any rejection note, and their invitations, including those of merged accounts.
- **Erasing a member** deletes their invitations. Their Identified answers stay without a name, as Anonymous ones. The surveys they made stay without a maker or rejection note.
- **Merging accounts** moves the surveys a person made. Invitations and answers stay where they are and are counted together.

## Architecture

**Owning services:** `SurveyService` (writing, approval, personal data), `SurveyResponseService` (answering), `SurveyResultsService` (results and exports), `SurveyInvitationDelivery` (invitations and reminders)
**Owned tables:** `surveys`, `survey_questions`, `survey_question_options`, `survey_invitations`, `survey_responses`, `survey_answers`
**Caching:** none.

| Public interface | For |
|---|---|
| `ISurveyAnalysisRead` | Reading surveys, answers and totals through the machine API (Backdoor) |
| `SurveysPermissions` | The two rights a work group gives over its surveys (Workgroups) |

What the code does on purpose, and a change could easily break:

- **No time is kept for a finished CompletionTracked answer.** A public start stores a fixed date in 1970, and the invitation has no "last changed" field. Adding either would link ballots to people.
- **One lock covers drafts, saves and submission.** Without it two clicks could store two ballots, and nobody could tell which to remove.
- **`SurveysCaller.CanAsync` is the one access rule** for pages, services and the machine API.
- **An invitation link holds only the invitation's id** and lasts 60 days. A link that fails is logged by reason, never with the link, because a log reader could answer with it.
- **A preview link gives no access.** It lasts 7 days, and the viewer must also be allowed to see the survey.
- **A completed invitation link stops working**, so the thank-you page depends on the browser session.
- **Invitation and reminder emails have fixed ids**, so sending again after a failure does not send a second copy.
- **The tier and the vote setting must be posted explicitly.** A missing field is an error, never "no".
- **Accepting a rewrite saves like any edit.** It keeps the stored value of an option whose label did not change, and removes the translations of the text.
- **Machine translation fills only empty fields**, never text somebody wrote.

## Reference

- [Routes](routing.md): pages and actions
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
- Features: [ranked voting](features/ranked-choice-voting.md), [grid questions](features/grid-questions.md), [information blocks](features/survey-information-blocks.md), [intro text](features/survey-intro-markdown.md), [invitation text](features/survey-invitation-email-copy.md), [preview](features/survey-preview.md)
