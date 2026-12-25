<!-- freshness:triggers
  src/Sections/Humans.Search/**
  src/Humans.Base/Interfaces/ISearchContributor.cs
  src/Sections/Humans.Users/Section.cs
  src/Sections/Humans.Teams/Section.cs
  src/Sections/Humans.Camps/Section.cs
  src/Sections/Humans.Shifts/Section.cs
  src/Sections/Humans.Events/Services/CachingEventService.cs
  src/Sections/Humans.Events/Section.cs
  src/Sections/Humans.Users/Data/CachingUserService.cs
  src/Sections/Humans.Teams/Services/CachingTeamService.cs
  src/Sections/Humans.Camps/Services/CachingCampService.cs
  src/Sections/Humans.Shifts/Services/ShiftManagementService.cs
  src/Sections/Humans.Shifts/Data/ShiftRepository.cs
  src/Sections/Humans.Shifts/Contracts/IShiftService.cs
  src/Sections/Humans.Users/Services/PersonSearchMatcher.cs
  src/Sections/Humans.Camps/Controllers/CampController.cs
  src/Sections/Humans.Teams/Controllers/TeamController.cs
  src/Sections/Humans.Shifts/Controllers/ShiftsController.cs
  src/Sections/Humans.Shifts/Models/ShiftBrowsePageBuilder.cs
  src/Sections/Humans.Teams/ViewComponents/TeamsSearchResultViewComponent.cs
  src/Sections/Humans.Users/ViewComponents/UserSearchResultViewComponent.cs
  src/Humans.Base/Extensions/StringSearchExtensions.cs
  src/Sections/Humans.Camps/ViewComponents/CampsSearchResultViewComponent.cs
  src/Sections/Humans.Shifts/ViewComponents/ShiftsSearchResultViewComponent.cs
  src/Sections/Humans.Events/ViewComponents/EventsSearchResultViewComponent.cs
-->
<!-- freshness:flag-on-change
  The GUID-vs-text visibility split, the contributed-category seam, and the Search-vs-HumanSearchViewComponent naming boundary — review when a contributor's category changes or when a destination page's own visibility gate changes.

  The trigger list reaches outside the section because Search owns no logic of its own: every
  invariant below is implemented in someone else's file. Each category is its section's ISearchContributor
  in that section's Section.cs (the field mask, the unbounded cap and the Events flag live there). The per-bucket visibility filters and GUID
  branches live in the four Caching*Service classes and ShiftManagementService (whose text branch
  delegates the active-event, IsVisibleToVolunteers and ILike predicates to
  ShiftRepository.cs). The Humans score tiers live in PersonSearchMatcher. The
  destination-page guarantee lives in CampController, TeamController and — because a rota hit links
  to /Shifts?departmentId=, not to the rota — ShiftsController plus ShiftBrowsePageBuilder. Events'
  Section.cs is listed because "four buckets never touch the DB" rests on IEventService being
  bound to CachingEventService.
-->

# Search

## Purpose

Search is the magnifying glass in the menu. A member types a name and finds the person, team, camp, shift rota or event, without knowing which page it is on.

**What good looks like.** The member finds what they remember in one try, and opens it with one click. Nothing turns up that the member would not find by browsing.

**Deliberate choices.** Each section decides what can be found in it and how well it matches; Search only puts the answers side by side. Every match is shown, because a cut-off list hid people. Results are grouped by kind and not ranked against each other. Admins find the hidden items of their own section here too, marked, so they need no second search. Pasting the id of a hidden camp or rota still finds it for anyone, because whoever has the id already knows about it; the page it opens decides who may look.

**Out of scope.** The person pickers inside forms (Users), and the filters on each section's own lists.

What members do here is in the [feature spec](../../../../docs/features/global/global-search.md).

## Invariants

- **Search-1.** Searching by text never finds a hidden team, whoever searches. A camp that is not public, a rota hidden from volunteers and an event that is not approved are found only by that section's own admin and Admin, and marked with their state.
- **Search-2.** Members find people by name and public profile text only; Users Admin, Board and Admin also find them by email address, legal name and private contact details.
- **Search-3.** Searching by id may find a camp or rota the searcher cannot open, without saying that it is hidden; a hidden team is found by its id only by Teams Admin, Board and Admin.
- **Search-4.** Every match is listed; no list is cut off.
- **Search-5.** Less than two characters searches nothing and shows a hint.
- **Search-6.** Search follows the [shared rule for unavailable data](../../../../docs/architecture/design-rules.md#unavailable-data).
- **Search-7.** The agent tool returns only the kind, name and id of each match, never which private detail matched.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Active member | Search everything, people by public details |
| Users Admin, Board, Admin | Also find people by private details |
| Camps Admin, Admin | Also find camps that are not public |
| Shifts Admin, Admin | Also find rotas hidden from volunteers |
| Events Admin, Admin | Also find events that were sent in but not approved |
| Agent tool `search` | The same search with its owner's rights |

## Negative Access Rules

- Someone who is not signed in **cannot** search.
- An admin role other than Users Admin, Board or Admin **cannot** find people by private details.
- Nobody but Events Admin and Admin **can** find an event that is not approved, not even by its id. A draft is found by nobody.
- Nobody **can** find a person whose profile was rejected.

## Concepts

- **Category**: one kind of result, contributed by the section that owns it: humans, teams, camps, shifts, and events while the event guide is switched on.
- **Hit**: one match, with a score its own section gave.
- **Global search** and **person picker** are different things: `<vc:human-search>` belongs to Users.

## Triggers

None.

## Architecture

**Owning services:** `SearchService` (asks every contributed category)
**Owned tables:** None: orchestrator over `ISearchContributor`.
**Caching:** none; the sections answer from their own memory, except Shifts and the unapproved events and hidden camps shown to admins, which come from the database.

Search has no public interface. A section joins by implementing `ISearchContributor`, which lives in Base.

What the code does on purpose, and a change could easily break:

- **Do not add a visibility check to the search by id.** Search-3 is a decision, not an oversight.
- **Do not add one privileged mode for all categories.** Each section widens its own, because one admin role must not open every kind.
- **A hit's `SortKey` is shown by the agent tool as its name**, so it must be the public name.
- **A shift hit opens the department's shifts**, not the rota, so a rota from a past event leads to a list without it.

## Reference

- [Global search](../../../../docs/features/global/global-search.md): what people do here
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): what each category reads
