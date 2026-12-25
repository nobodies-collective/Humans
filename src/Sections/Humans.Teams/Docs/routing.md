<!-- freshness:triggers
  src/Sections/Humans.Teams/Controllers/**
-->
<!-- freshness:flag-on-change
  The pages and actions of Teams: review when a route is added, renamed or removed.
-->

# Teams routes

Who may use them: [authorization](authorization.md). Every route is under `/Teams`. A team's files and groups are at `/Google/Teams/{slug}/Resources`, its roles at `/Roles/Team/{slug}`.

| Page | Shows |
|------|-------|
| `/` | The directory; anonymous visitors see public teams |
| `/Tree` | Departments and their sub-teams as a tree |
| `/My` | Your teams and requests |
| `/{slug}` | One team |
| `/{slug}/Join` | The join form |
| `/{slug}/Members` | Members and open requests |
| `/{slug}/Roster` | Members with legal names |
| `/{slug}/EditPage` | The text, images and calls to action of the team page |
| `/{slug}/EarlyEntry` | Early-entry grants, only where early entry is on |
| `/{teamId}/SendMessage/{id}` | A message to a member, sent as the team |
| `/Summary` | Every team, for administrators |
| `/Create`, `/{id}/Edit` | Make a team; change its settings |

| Action (POST) | Does |
|---------------|------|
| `/{slug}/Join`, `/{slug}/Leave` | Joins or asks to join; leaves |
| `/Requests/{id}/Withdraw` | Withdraws your request |
| `/{slug}/Requests/{requestId}/Approve`, `…/Reject` | Decides a request |
| `/{slug}/Members/Add`, `/{slug}/Members/{userId}/Remove` | Adds or removes a member |
| `/{slug}/Members/{userId}/ProvisionEmail` | Makes an @nobodies.team account for a member |
| `/{slug}/PageImages/Add`, `…/Delete` | Adds or deletes an image of the team page |
| `/{slug}/EarlyEntry/Add`, `…/Edit`, `…/Remove` | Changes the grants |
| `/{teamId}/Notes/{id}/Add` | Adds a note about a volunteer; the notes show on the profile page |
| `/{id}/Delete` | Deactivates the team; nothing is deleted |
| `/{id}/EraseMembers` | Deletes a deactivated team's people data |

The pages also call `/{slug}/Members/Search`, `/{slug}/EarlyEntry/LookupTicket` and `/{teamId}/GoogleResources` (GET, JSON).
