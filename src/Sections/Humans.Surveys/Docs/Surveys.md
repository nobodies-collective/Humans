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

- **Surveys-29.** A survey goes out only after a Surveys Admin has approved it.
- **Surveys-1.** Only an Identified answer is linked to the person who gave it.

  | Tier | Answer names the person | Records that they answered | Can be resumed | Personal data (GDPR export, drill-down, API) |
  |------|------|------|------|------|
  | **Identified** | yes | yes | yes | yes |
  | **CompletionTracked** | no | yes | no | no |
  | **Anonymous** | no | no | no | no |
- **Surveys-2.** Humans never records when a person finished a CompletionTracked answer, because the time could show which answer is theirs.
- **Surveys-6.** An answer given through an invitation link counts as the invited person's, whoever is signed in.
- **Surveys-9.** The wording check sends the language model the survey's text and numbers about the audience, never answers or names.
- **Surveys-10.** A survey can be sent to the Asociados, but no survey is binding.
- **Surveys-19.** A person can submit one Identified or CompletionTracked answer per survey, and any number of Anonymous ones.
- **Surveys-33.** Invitations and reminders are not marketing: a marketing opt-out does not stop them.
- **Surveys-34.** An invited person gets at most one reminder for a survey.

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

## Concepts

- **Tier**: how an answer relates to the person (Surveys-1).
- **Invitation**: a person's place in a survey: whether they were invited, started and finished. It never holds an answer. A signed-in person who answers through the public link gets one too, unless they answer as Anonymous.
- **Public link**: an address anyone can be given, at `/Survey/{slug}`.
- **Shared results**: a setting, made while the survey is a Draft, that lets members see the totals.
- **Wording check**: advice from a language model on the text, shown before a survey goes out.

## Triggers

- **An Anonymous answer** leaves the invitation open, so that person may still get the reminder.
- **Erasing a member** keeps their Identified answers and the surveys they made, without their name.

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
