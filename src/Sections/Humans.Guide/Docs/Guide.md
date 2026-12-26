<!-- freshness:triggers
  src/Sections/Humans.Guide/**
  src/Humans.Base/Services/GitHubGuideContentSource.cs
  src/Humans.Base/Configuration/GuideSettings.cs
  docs/guide/**
  src/Humans.Web/Views/Shared/_LoginPartial.cshtml
-->
<!-- freshness:flag-on-change
  Guide page role-scoped block visibility, cache TTL, refresh trigger rules, or file set — review when GuideController/GuideSegmenter/GuideFilter/GuideRolePrivilegeMap/GuideFiles or guide markdown content changes.
-->

# Guide

## Purpose

Guide is the handbook inside Humans. It explains each part of the app in plain language, with links to the pages it talks about.

**What good looks like.** A member finds out how something works without asking anyone, and is not bothered with instructions for a role they do not have. A coordinator or admin finds their own instructions on the same page. A correction is visible within hours, without a new release.

**Deliberate choices.** The handbook is written on GitHub, not in the app, so every change is reviewed. It is written in English only; the titles and menus around it are translated. Anyone may read the general part, signed in or not. What a reader sees follows their roles.

**Out of scope.** Answering questions (the Assistant, in Agent), the legal documents (Consent) and the programme of the event (Events).

Who reads what is in the [feature spec](features/in-app-guide.md).

## Invariants

- **Guide-1.** Text for volunteers, and all text outside a role's own part, is visible to everyone, signed in or not.
- **Guide-2.** Handbook text for coordinators is visible to coordinators of any team.
- **Guide-8.** Handbook text marked for Board and admins is visible to everyone with the Board or Admin role.
- **Guide-3.** When a part of a handbook page names a role, holders of that role can see that part too.
- **Guide-4.** Anyone who can see a handbook part for Board and admins can also see the parts for coordinators on the same page.
- **Guide-5.** Text a reader may not see is left out before the page is made, so it is not in the page's source either.
- **Guide-6.** A reader who may see every part of a handbook page gets the page exactly as it was written.
- **Guide-7.** Only an Admin can refresh the handbook.
- **Guide-9.** The result of a handbook refresh names every page that could not be fetched.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone, also when not signed in | Read the general text and the parts for volunteers |
| Coordinator of any team | Also read every part for coordinators |
| Camp lead | Also read the coordinator parts that name Camp Lead |
| Holder of an admin role | Also read the parts that name their role |
| Board, Admin | Read everything |
| Admin | Refresh the handbook from GitHub |

## Negative Access Rules

- A camp lead **cannot** see a handbook part for coordinators that does not name Camp Lead.
- Somebody with an admin role **cannot** see a handbook part that is only for other admin roles.
- Nobody **can** write or change the handbook in the app.

## Concepts

- **Guide page**: one file in `docs/guide/`, shown at `/Guide/<name>`.
- **Part for a role**: a heading `## As a …` and the text under it, up to the next heading of that size.
- **Named role**: a role in brackets after that heading, such as `(Teams Admin)`.

## Triggers

- **When GitHub does not answer**, a handbook page that Humans still holds in memory from recent reading is shown.
- **When GitHub does not answer**, a handbook page that Humans does not hold in memory says it is unavailable for the moment.

## Architecture

**Owning services:** `GuideContentService` (fetches and keeps the pages), `GuideRoleResolver` (what the reader is), `GuideSegmenter` and `GuideFilter` (which parts they see), `GuideRenderer`
**Owned tables:** None: the pages come from GitHub.
**Caching:** pages are held in memory, split into parts but not filtered, for `Guide:CacheTtlHours` (6 by default) after they were last read. Asking for a page that is not held fetches all of them.

Guide has no public interface.

What the code does on purpose, and a change could easily break:

- **`docs/guide/` is read from `main` while the app runs.** Moving or renaming the folder breaks the handbook on every running copy at once.
- **A named role must be a title from Auth's role list, or Camp Lead.** A misspelt one gives the part to nobody except Board and Admin.
- **Camp Lead does not come from the reader's system roles.** It means leading at least one camp, and is asked of Camps.
- **Headings are found by the Markdown parser**, so a `##` inside a code example never opens or closes a part.
- **A page must be listed in `GuideFiles`** as well as exist as a file.
- **The `github` health check is about the legal documents**, not the handbook.

## Reference

- [In-app guide](features/in-app-guide.md): who reads what, and how pages are written
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service reads what from other sections
