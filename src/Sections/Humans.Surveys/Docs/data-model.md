<!-- freshness:triggers
  src/Sections/Humans.Surveys/Domain/**
  src/Sections/Humans.Surveys/Data/Configurations/**
-->
<!-- freshness:flag-on-change
  The tables Surveys owns and what their fields mean: review when an entity or its EF configuration changes.
-->

# Surveys data model

The rules are in [Surveys.md](Surveys.md).

Ids of members, teams and work groups are scalar: no table has a foreign key or navigation property to another section.

## Survey

**Table:** `surveys`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| Title / Intro / ThankYou | LocalizedText | jsonb (culture → text); default `'{}'::jsonb`. Intro is Markdown. |
| InvitationEmailSubject / InvitationEmailMessage | LocalizedText | optional custom initial-invitation copy; jsonb default `'{}'::jsonb` means use standard localized wording |
| DefaultCulture | string | max 10; fallback culture for resolution |
| AllowAnonymous | bool | gates the anonymity selector and the public slug |
| IsAsociadoVote | bool? | binding Asociado vote; null and false both mean an ordinary survey |
| Status | SurveyStatus | string-converted; Draft / PendingApproval / Open / Closed |
| OpensAt / ClosesAt | Instant? | optional open/close window; closing by hand sets `ClosesAt` to now unless it already passed; reopening clears a passed one |
| AudienceType | SurveyAudienceType? | string-converted; null = no audience |
| AudienceTeamId | Guid? | Team, when `AudienceType = Team` |
| AudienceLoggedInSince | Instant? | cutoff for `LoggedInSince` |
| PublicSlug | string? | max 80; the public link; null = invite-only |
| PublicStartedCount | int | starts through the public link, counted without saying who |
| CreatedByUserId | Guid | the maker; empty after erasure |
| OwnerKind / OwnerId | string? (max 40) / Guid? | the work group the survey was made for (`"Workgroup"` and its id); null = made for no group |
| ShareResults | bool? | true = totals are shared after close; null and false mean not shared |
| SubmittedAt | Instant? | when it entered PendingApproval; cleared on approve and reject |
| RejectionNote | string? | max 4000; the reviewer's note, cleared on resubmit and approve |
| CreatedAt / UpdatedAt | Instant | |

**Indexes:** `Status`; `PublicSlug` unique (filtered to non-null).

The languages a survey has are read from its texts; there is no column for them.

## SurveyQuestion

**Table:** `survey_questions`, deleted with their survey

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| SurveyId | Guid | FK → Survey, Cascade |
| PageNumber / Order | int | page sequencing |
| Type | SurveyQuestionType | string-converted |
| Prompt / HelpText / RatingMinLabel / RatingMaxLabel | LocalizedText | jsonb |
| IsRequired | bool | |
| RatingMin / RatingMax | int? | rating-question range |
| GridSelectionMode | GridSelectionMode? | string-converted; Single / Multiple for Grid questions |
| GridRows | List&lt;SurveyGridRow&gt;? | jsonb; ordered stable row `Value` + localized label |
| InformationImages | List&lt;SurveyInformationImage&gt;? | nullable jsonb; up to five public storage keys with localized label and alt text |
| RankedSettings | RankedQuestionSettings? | jsonb; allow equal ranks, allow reject, official method; RankedChoice only, frozen at the first saved answer |
| RankedUnavailableOptionValues | List&lt;string&gt;? | jsonb; option values struck from the count after close; never rewrites a ballot |
| ShowIf | BranchCondition? | jsonb skip-logic |
| Comment | SurveyCommentSettings? | jsonb; Single/Multi choice comment box: localized prompt plus trigger option values (empty = any option); null = no comment. The text is stored on the choice answer and kept only while a trigger option is picked |

**Index:** `(SurveyId, PageNumber, Order)`.

## SurveyQuestionOption

**Table:** `survey_question_options`, deleted with their question

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| QuestionId | Guid | FK → SurveyQuestion, Cascade |
| Order | int | |
| Value | string | max 100; stable key, not localized; used by branching, exports and as a Grid column key |
| Label | LocalizedText | jsonb |

**Index:** `(QuestionId, Order)`.

## SurveyInvitation

**Table:** `survey_invitations`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| SurveyId | Guid | FK → Survey |
| UserId | Guid | the invited person |
| SentAt | Instant? | when the invite email was queued |
| LatestEmailStatus | EmailOutboxStatus? | string-converted; whether queueing the email worked, not whether it arrived |
| ReminderSentAt | Instant? | when the one reminder was queued |
| Completed | bool | a flag only, never a time (Surveys-2) |
| Started | bool | set on moving past the intro; a flag only, never a time |
| CreatedAt | Instant | |

**Indexes:** unique `(SurveyId, UserId)` (one row per person); `(SurveyId, Completed, SentAt)` (reminder sweep). There is no `UpdatedAt` column, because it would give away when someone finished.

## SurveyResponse

**Table:** `survey_responses`

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| SurveyId | Guid | FK → Survey |
| InvitationId | Guid? | set only for Identified; FK → SurveyInvitation, SetNull |
| UserId | Guid? | set only for Identified; the respondent |
| Anonymity | ResponseAnonymity | string-converted |
| InputMethod | SurveyInputMethod | string-converted; UserSpecificLink / Slug; a resumed draft takes the link it was last answered through |
| Culture | string | max 10; the culture the response was answered in |
| SubmittedAt | Instant? | null = in-progress Identified draft (resumable); set at final submit |

**Indexes:** `SurveyId`; `(SurveyId, UserId)` (resume lookup).

## SurveyAnswer

**Table:** `survey_answers`, deleted with their response

| Property | Type | Notes |
|----------|------|-------|
| Id | Guid | PK |
| ResponseId | Guid | FK → SurveyResponse, Cascade |
| QuestionId | Guid | FK → SurveyQuestion, Restrict |
| SelectedOptionValues | List&lt;string&gt; | jsonb; stable option `Value`s |
| TextValue | string? | max 4000 |
| RatingValue | int? | |
| GridSelections | Dictionary&lt;string, List&lt;string&gt;&gt;? | jsonb; stable row key → selected stable column keys |
| RankedValue | RankedAnswer? | jsonb; ordered rank groups of stable option values plus a rejected set |

**Indexes:** `ResponseId`; `QuestionId`.

## Enums

| Enum | Values |
|------|--------|
| SurveyStatus | Draft, PendingApproval, Open, Closed |
| SurveyQuestionType | SingleChoice, MultiChoice, ShortText, LongText, Rating, Grid, Information, RankedChoice |
| GridSelectionMode | Single, Multiple |
| ResponseAnonymity | Identified, CompletionTracked, Anonymous |
| SurveyInputMethod | UserSpecificLink, Slug |
| SurveyAudienceType | Team, AllActiveMembers, TicketHolders, ShiftParticipants, LoggedInSince, Asociados |
| BranchCombine | All, Any |
| BranchOperator | Is, IsNot, Answered, NotAnswered |

`LocalizedText` holds one text per culture. It and the other nested types are stored as jsonb.
