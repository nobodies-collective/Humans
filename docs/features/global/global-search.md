<!-- freshness:triggers
  src/Sections/Humans.Events/Services/CachingEventService.cs
  src/Sections/Humans.Events/Section.cs
  src/Sections/Humans.Search/**
  src/Sections/Humans.Users/Data/CachingUserService.cs
  src/Sections/Humans.Teams/**
  src/Sections/Humans.Camps/Services/CachingCampService.cs
  src/Sections/Humans.Shifts/Services/ShiftManagementService.cs
  src/Sections/Humans.Shifts/Data/ShiftRepository.cs
  src/Sections/Humans.Users/Services/PersonSearchMatcher.cs
  src/Sections/Humans.Camps/Controllers/CampController.cs
  src/Sections/Humans.Shifts/Controllers/ShiftsController.cs
  src/Sections/Humans.Shifts/Models/ShiftBrowsePageBuilder.cs
  src/Sections/Humans.Camps.Contracts/CampSearchHit.cs
  src/Sections/Humans.Events/Contracts/EventSearchHit.cs
  src/Sections/Humans.Users/ViewComponents/UserSearchResultViewComponent.cs
  src/Sections/Humans.Camps/ViewComponents/CampsSearchResultViewComponent.cs
  src/Sections/Humans.Shifts/ViewComponents/ShiftsSearchResultViewComponent.cs
  src/Sections/Humans.Events/ViewComponents/EventsSearchResultViewComponent.cs
  src/Humans.Base/Extensions/StringSearchExtensions.cs
  src/Sections/Humans.Shifts/Contracts/IShiftService.cs
  src/Sections/Humans.Teams.Contracts/TeamSearchHit.cs
  src/Humans.Base/Interfaces/ISearchContributor.cs
  src/Sections/Humans.Users/Section.cs
  src/Sections/Humans.Camps/Section.cs
  src/Sections/Humans.Shifts/Section.cs
  src/Sections/Humans.Tasks/Section.cs
  src/Sections/Humans.Workgroups/Section.cs
  src/Sections/Humans.Surveys/Services/SurveySearch.cs
  src/Sections/Humans.Rideshare/Section.cs
-->
<!-- freshness:flag-on-change
  Global search journeys, enabled categories or destination access behavior may have changed. The Search section owns the functional contract.
-->

# Global Search

Members find a person, team, camp, rota, event, task, workgroup, survey or ride without first choosing the right list page. The navigation search icon opens `/Search`, which groups results by their owning section.

## User Stories

### US-GS.1: Open the global search
**As an** authenticated user
**I want to** open search from the top navigation
**So that** I can find things from any page

**Acceptance Criteria:**
- The navigation search icon opens an empty search form.
- Empty or one-character queries show guidance rather than every record.

### US-GS.2: Search by name across sections
**As an** authenticated user
**I want to** see grouped, ranked results
**So that** I can open the right page without knowing its section

**Acceptance Criteria:**
- Each enabled category has its own heading, icon, count and ranked rows.
- Category chips preserve the query and select one category or all categories.
- Every match is available; disabled categories disappear from the search UI.
- A successful search with no matches shows the empty state; a failed search shows unavailable feedback.

### US-GS.3: Match by the right fields
**As an** authenticated user
**I want** search to use public information belonging to each entity
**So that** results reflect the thing I remember

**Acceptance Criteria:**
- Human names and public profile text can find a person; Users Admin, Board and Admin viewers also match emails, legal names and private contact fields. Private notes and emergency information never match.
- Team, camp-season, rota and workgroup names find those entities; approved event titles and descriptions find events; titles find tasks and surveys; a place finds rides and ride requests.
- Results link to their owning section's normal surface.

### US-GS.4: Section admins also find their own hidden items
**As a** Camps, Shifts or Events Admin
**I want** text search to include my section's hidden items, marked
**So that** I find a pending camp without opening the admin page first

**Acceptance Criteria:**
- Members find only public camps, rotas open to volunteers and approved events.
- Camps Admin also finds camps that are not public, Shifts Admin hidden rotas, and Events Admin events that were sent in but not approved. Admin finds all three. Each one carries its state, such as Pending or Hidden.
- An unapproved event opens the moderation tab that lists it.
- A hidden team is never found by text.
- Person search widens for Users Admin, Board and Admin, and only to the fields named above.

### US-GS.5: A GUID query resolves straight to the entity
**As** someone holding an entity ID
**I want to** paste it into search
**So that** I can reach the owning section without choosing its search window

**Acceptance Criteria:**
- An ID can locate an entity outside the normal text filters where its section permits that lookup.
- Human eligibility still applies, and an unapproved event is found only by Events Admin and Admin.
- Opening a result applies the destination's access and event scope. A result does not promise permission to view it.

## Functional contract

The rules are in the [Search invariants](../../../src/Sections/Humans.Search/Docs/Search.md#invariants). [Person search](../../../src/Sections/Humans.Users/Docs/Users.md#invariants) owns the shared human-search convention; inline person pickers are a different surface from `/Search`.

Search does not traverse relationships to pull in related entities, and the navigation does not provide cross-section as-you-type autocomplete. Finding hidden teams by text remains a separate proposal ([nobodies-collective/Humans#693](https://github.com/nobodies-collective/Humans/issues/693)).
