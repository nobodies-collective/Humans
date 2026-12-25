<!-- freshness:triggers
  src/Sections/Humans.Surveys/Controllers/**
  src/Sections/Humans.Backdoor/Controllers/BackdoorSurveysController.cs
-->
<!-- freshness:flag-on-change
  Survey routes and who may open them: review when a controller route or policy changes.
-->

# Surveys routes

The rules are in [Surveys.md](Surveys.md). "Runs it" means the survey's maker, or its work group's coordinators; "reads all" means Surveys Admin, Board and Admin; "manages" means Surveys Admin and Admin.

## Writing and managing

All under `/Survey/Admin`, for any member with full access to the app.

| Route | Who | What |
|-------|-----|------|
| `GET /` | Any member | The surveys they may see |
| `GET /Create` | Any member | New survey |
| `GET /Edit/{id}`, `POST /Save` | Runs it while a Draft; manages | The builder |
| `GET`, `POST /Translate/{id}`, `POST /Translate/{id}/Fill` | Same | Translations; Fill translates the empty texts by machine |
| `GET /Preview/{id}`, `/Preview/{id}/Page`, `/Preview/{id}/ThankYou` | May see it | The survey as a respondent sees it |
| `GET`, `POST /Preview/{id}/Email` | May see it | The invitation email; POST sends it to yourself |
| `GET /Check/{id}`, `/Check/{id}/Result` | May submit, open or approve it | Wording check, which holds the Submit, Open and Approve buttons |
| `POST /Check/{id}/Accept` | May edit it | Take over one suggested rewrite |
| `POST /Submit/{id}` | Runs it, while a Draft | Send it for approval |
| `GET /Queue` | Reads all | Surveys waiting for approval |
| `POST /Approve/{id}`, `/Reject/{id}` | Manages | Approve and send, or return with a reason |
| `POST /Open/{id}`, `/Close/{id}` | Manages | Open, reopen or close |
| `GET /Send/{id}` | Reads all | Who will be invited |
| `POST /Send/{id}` | Manages | Send the invitations |
| `GET /Official/{id}` | Reads all | Your own way into the survey: your invitation link, or else the public link |
| `GET /Results/{id}` | Reads all; runs or sees it once Closed; any member if shared | Results |
| `POST /Results/{id}/RankedAvailability` | Manages, once Closed | Mark ranked options unavailable |
| `GET /Results/{id}/Export.csv`, `/Export.json` | Manages; runs it once Closed | Download |

## Answering

| Route | Who | What |
|-------|-----|------|
| `GET /Survey/Answer?t={token}`, then `/Answer/Start`, `/Page`, `/ThankYou` | Anyone with the link; it decides who is answering, not the sign-in | Answer from an invitation |
| `GET /Survey/{slug}`, then `/{slug}/Start`, `/Page`, `/ThankYou` | Anyone, or signed-in members of the audience when anonymous answers are off | Answer from the public link |

`Admin` and `Answer` are taken, so they cannot be a public link.

## Machine API

`/api/backdoor/surveys` lists surveys. `/{id}`, `/{id}/responses` and `/{id}/aggregates` give one survey, its answers and its totals. It is read-only and needs a personal key; see [Backdoor](../../Humans.Backdoor/Docs/Backdoor.md).
