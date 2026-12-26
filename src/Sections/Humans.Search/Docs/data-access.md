# Search — Data Access

## Search

Project: `src/Sections/Humans.Search`. No owned DB tables.

### SearchService (Scoped)

No repository. Pure read-aggregation over `IEnumerable<ISearchContributor>`:
each section contributes its own category and calls its own read interface
(Users `IUserService`, Teams `ITeamService`, Camps `ICampService`, Shifts
`IShiftService`, Events `IEventService` behind `Features:Events`, Tasks `ITaskService`,
Workgroups `IWorkgroupService`, Surveys `SurveySearch`, Rideshare `IRideshareService`). No DB access
of its own, no cache. Humans, Teams, Camps, Events, Workgroups and Rideshare are
served from their owners' cached projections; Shifts is answered by the Shifts repository
(Postgres `ILike`), and Tasks and Surveys read their lists from the database once per search. Display fields are rendered by the owning section's own
search-result view component, so this service returns ids/ordering only.

---
