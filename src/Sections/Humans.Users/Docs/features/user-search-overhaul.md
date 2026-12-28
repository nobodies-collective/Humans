<!-- freshness:triggers
  src/Sections/Humans.Users/Services/PersonSearchMatcher.cs
  src/Humans.Base/Users/PersonSearchFields.cs
  src/Sections/Humans.Users/Data/CachingUserService.cs
  src/Sections/Humans.Search/Controllers/SearchController.cs
  src/Sections/Humans.Users/Controllers/ProfileApiController.cs
  src/Sections/Humans.Teams/**
  src/Sections/Humans.Shifts/Controllers/ShiftAdminController.cs
  src/Sections/Humans.Shifts/Controllers/ShiftDashboardController.cs
  src/Sections/Humans.Shifts/Helpers/ShiftVolunteerSearchBuilder.cs
-->
<!-- freshness:flag-on-change
  Search scope authorization model (LegalName/Admin gating, never-searchable fields) and matcher semantics (resolved name, accent folding, token split). Review when the matcher, PersonSearchFields, or search endpoints change — especially the §Follow-up per-window scope flip landing.
-->

# Human Search

Humans can find one another using the name they see on screen, even when its spelling includes accents or its words are typed in another order. Public discovery preserves the distinction between burner names and legal identities.

The rules are in [Users](../Users.md#invariants).

## What is searched

| Searcher | Fields |
|---|---|
| Name pickers | Burner name |
| Any active member | Also city, bio, pronouns, interests, volunteer history, and contact fields and confirmed addresses shared with all active members |
| Users Admin, Board, Admin | Also legal names, every confirmed address and every contact field |

Never searched: emergency contacts, notes and medical conditions.

- Accents and capitals do not matter: `istanbul` finds `İstanbul`.
- Every word typed must be in the name, in any order. Other fields must contain the text as typed.
- Names come before other matches: first the exact name, then names that start with the text, then names with a word that does.
- A pasted account id finds that person, or the survivor of a merge.

## Proposed coordinator legal-name expansion

This remains unimplemented: team and shift volunteer pickers currently select `Name`, and the profile search API has no `manage` scope. The Users admin directory already uses `AdminAll`.

The proposal is to let appropriately authorized team/shift management windows search `Name | Bio | LegalName`, including role-assignment candidates, and to offer a role-checked `scope=manage` for inline management pickers. Public `/Search` and ordinary profile pickers must keep legal names excluded. This proposal is not the current search contract.

Accent folding for non-person entity searches (teams, camps, shifts and events) is outside this feature.
