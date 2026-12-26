<!-- freshness:triggers
  src/Sections/Humans.Surveys/**
-->
<!-- freshness:flag-on-change
  Anonymity encoding (Identified/CompletionTracked/Anonymous), the no-completion-timestamp rule, server-side branching, idempotent invite ledger, and the no-cross-section-nav FK style — review when Survey service/entities/configs/controllers change.
-->

# Surveys

## Purpose

Surveys asks members and the public questions, and gives the association answers it can trust.

**What good looks like.** Any member can write a survey, and it goes out once a Surveys Admin has looked at it. People answer on a phone, in their own language, without needing help. They know before they start whether their name goes with the answer, and that promise holds afterwards, even against an Admin. Results are ready to read when the survey closes.

**Deliberate choices.** We run surveys ourselves, so members' answers never go to an outside survey company. The respondent chooses how they are represented where the survey allows it. We would rather lose a fact, such as when somebody finished, than keep something that could give away who wrote what. Writing a survey is open to every member; only a Surveys Admin decides that it goes out.

**Out of scope.** Binding votes, which are assembly votes in Governance, and Board votes on applications. Results are for reading and export; deeper analysis happens elsewhere.

## Invariants

### Privacy

- **Surveys-1.** Only an Identified answer is linked to the person who gave it.

  | Tier | Answer names the person | Records that they answered | Can be resumed | Personal data (GDPR export, drill-down, API) |
  |------|------|------|------|------|
  | **Identified** | yes | yes | yes | yes |
  | **CompletionTracked** | no | yes | no | no |
  | **Anonymous** | no | no | no | no |

- **Surveys-2.** The system never records when a person finished a CompletionTracked answer, or started one through the public link, because the time could show which answer is theirs.
- **Surveys-3.** Where a person may choose a tier for their answers, Identified is preselected.
- **Surveys-38.** Where a person may choose a tier for their answers, they cannot start the survey without a valid choice.
- **Surveys-4.** The tier is fixed as CompletionTracked in an Asociado vote, Identified in a survey that does not allow anonymous answers, and Anonymous for a signed-out visitor on the public link.
- **Surveys-5.** Submitting as CompletionTracked deletes the person's unfinished Identified draft for that survey.
- **Surveys-6.** An answer given through an invitation link counts as the invited person's, whoever is signed in.
- **Surveys-39.** Every invitation and reminder email asks the invited person not to forward it, because an answer through its link counts as that person's.
- **Surveys-7.** When a person signs out or switches account, their Identified or CompletionTracked session on the public link ends before any of their answers are shown.
- **Surveys-8.** Written answers and comments in the results carry no name, except in the drill-down of Identified respondents.
- **Surveys-9.** The wording check sends the language model the survey's own text and audience facts as counts and categories, never answers, user IDs or names taken from accounts.

### Asociado votes

- **Surveys-10.** An Asociado vote invites only Asociados.
- **Surveys-11.** An Asociado vote can be answered only while the invited person is a current Asociado with an active account, whatever the consent review says.
- **Surveys-12.** An account that was merged into another cannot vote, so one Asociado never holds two ballots.
- **Surveys-13.** Until an Asociado vote is Closed, nobody, Admins included, can see or export anything derived from its answers; participation counts stay visible.
- **Surveys-14.** After an Asociado vote closes, its ballots are shown and exported without name, account or time, and not in the order they were submitted.
- **Surveys-15.** An Asociado vote's questions, audience and settings can change only while it is a Draft, except for the availability of ranked options (Surveys-18).
- **Surveys-16.** A closed Asociado vote cannot be reopened.

### Ranked questions

- **Surveys-17.** In any survey, ranked questions cannot be added or removed, and their options, option order and settings cannot change, once any answer has been saved, drafts included.
- **Surveys-18.** After a survey closes, a Surveys Admin or Admin can mark ranked options unavailable or restore them.
- **Surveys-40.** Marking a ranked option unavailable or restoring it leaves the saved ballots as they are.
- **Surveys-41.** After a ranked option is marked unavailable, the results show both the original result and the result using only the available options.

### Answering

- **Surveys-19.** A person can submit at most one Identified or CompletionTracked answer per survey, counting every account merged into theirs.
- **Surveys-42.** A person can submit more than one Anonymous answer to the same survey.
- **Surveys-20.** A survey can be answered only while it is Open and inside its opening and closing dates.
- **Surveys-21.** An Open survey whose closing date has passed is Closed everywhere: lists, results, sending and answering.
- **Surveys-22.** If a survey allows anonymous answers, anyone with the public link can answer.
- **Surveys-43.** If a survey does not allow anonymous answers, only a signed-in person can answer through its public link.
- **Surveys-44.** If a survey without anonymous answers has an audience, only people in that audience can answer through its public link.
- **Surveys-45.** Access through the public link is checked on every page of the survey.
- **Surveys-23.** A question hidden by its show-if condition is never required.
- **Surveys-46.** Any answer to a question hidden by its show-if condition is discarded at submission.
- **Surveys-24.** A show-if condition can only depend on an earlier question and on options that question still has, and never on a Grid, Information or ranked question.
- **Surveys-25.** A text answer over 4,000 characters, a rating outside the range, or more than one pick on a single-choice question goes back to the respondent to correct; it is never cut short or saved.
- **Surveys-26.** A survey with no question to show the respondent says so; it never reports itself as completed.
- **Surveys-27.** Every question except Information needs a prompt.
- **Surveys-47.** A choice question needs at least one option.
- **Surveys-48.** A ranked question needs at least two options.
- **Surveys-28.** Changing a text in the survey's default language removes its translations, so no translation describes old wording.

### Approval and sending

- **Surveys-29.** A submitted survey leaves the approval queue only when a Surveys Admin or Admin approves it, which opens it and sends the invitations, or rejects it back to Draft with a written reason.
- **Surveys-30.** A survey whose audience is empty or incomplete cannot be approved; it stays in the queue.
- **Surveys-31.** The wording check is advice: neither its findings nor its failure stops a survey from being submitted, opened or approved.
- **Surveys-32.** Sending a survey again invites only people who, on any account merged into theirs, were neither invited before nor completed the survey.
- **Surveys-49.** Sending a survey again never withdraws an earlier invitation.
- **Surveys-33.** Invitations and reminders are not marketing: a marketing opt-out does not stop them.
- **Surveys-34.** An invited person gets at most one reminder for a survey.
- **Surveys-50.** A survey reminder is sent no earlier than seven days after the invitation.
- **Surveys-51.** A survey reminder goes only to invited people who can still answer and have not completed the survey.
- **Surveys-52.** An invitation held by an account that was merged away gets no reminder.
- **Surveys-35.** The All active members and Shift participants audiences include only active accounts, never suspended, rejected, incomplete, merged or deleted ones, or ones awaiting deletion.
- **Surveys-53.** The Consent Admin's review does not affect who is in the All active members and Shift participants audiences.
- **Surveys-36.** Previewing a survey or its invitation email creates no invitation, answer or participation count.
- **Surveys-54.** A survey and its invitation email can be previewed in any status.
- **Surveys-37.** The response rate is completed invitations divided by sent invitations; Anonymous answers and people who only used the public link do not count towards it.
- **Surveys-55.** The Logged in since audience also includes people who have not finished joining.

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
- A maker or coordinator **cannot** see the results of a survey before it closes.
- A maker or coordinator **cannot** open or send a survey.
- Work group members **cannot** make, edit, submit or export the group's surveys.
- Board **cannot** change, approve or export a survey it does not run.
- A coordinator **cannot** take a survey out of its work group, or move it to a group they do not coordinate; a Surveys Admin or Admin can.
- Results, exports and the machine API **cannot** show who gave a CompletionTracked or Anonymous answer, or any ballot in an Asociado vote.
- A submitted answer **cannot** appear in the audit log, because its time and actor would name the respondent.
- Somebody who could not submit, open or approve a survey at that moment **cannot** open its wording check.
- Somebody who may not edit a survey **cannot** accept a rewrite from its wording check.
- The Logged in since audience **cannot** include suspended, rejected, merged or deleted accounts, or ones awaiting deletion.

## Concepts

- **Tier**: how an answer relates to the person (Surveys-1).
- **Invitation**: a person's place in a survey: whether they were invited, started and finished. It never holds an answer. A signed-in person who answers through the public link gets one too, unless they answer as Anonymous.
- **Public link**: an address anyone can be given, at `/Survey/{slug}`.
- **Asociado vote**: a survey that only Asociados are invited to. It follows its own rules, and its result binds nobody.
- **Shared results**: a setting, made while the survey is a Draft, that lets members see the totals.
- **Wording check**: advice from a language model on the text, shown before a survey goes out.

## Triggers

- **Sending a survey**, or approving a submitted one, emails each new person in their own language.
- **Sending a survey**, or approving a submitted one, tells the Admin how many emails could not be put in the sending queue.
- **Every morning**, the survey reminders that are due are sent (Surveys-34).
- **An open invitation** shows among a member's things to do on Home until they complete the survey or it can no longer be answered.
- **An Anonymous answer** leaves the invitation open, so that person may still get the reminder and see the entry on Home.
- **Every change, submission for approval, approval, rejection, opening, closing, sending, reminder and export of a survey** is audited.
- **A data export** contains a member's Identified answers, including saved drafts marked as not submitted.
- **A data export** contains the surveys a member made with any rejection note, and their invitations, including those of merged accounts.
- **Erasing a member** keeps their Identified answers without a name, as Anonymous ones.
- **Erasing a member** deletes their survey invitations.
- **Erasing a member** keeps the surveys they made, without a maker or rejection note.
- **Merging accounts** moves the surveys a person made to the surviving account.
- **Merging accounts** leaves survey invitations and answers where they are, but counts them together as one person's.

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
