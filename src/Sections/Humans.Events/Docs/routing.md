<!-- freshness:triggers
  src/Sections/Humans.Events/Controllers/**
-->
<!-- freshness:flag-on-change
  The pages, actions and API of Events: review when a route is added, renamed or removed.
-->

# Events routes

The rules are in [Events.md](Events.md); who may call what is in [authorization.md](authorization.md). All but the Settings tab answer "not found" while Events is closed.

| Page | Shows |
|---|---|
| `/Events/Browse` | The approved guide, with filters |
| `/Events/Schedule` | My favourites, day by day |
| `/Events/MySubmissions` | My events, and those of camps I may send in for |
| `/Events/Submit`, `/Events/Submit/{eventId}/Edit` | Send in or edit my event; `/Withdraw` takes it out |
| `/Events/Barrio/{slug}/Submit`, `/Events/Barrio/{slug}/{eventId}/Edit` | The same for a camp's event |
| `/Events/Barrio/{slug}/BulkUpload`, `/BulkUpload/Template` | Upload a camp's events as CSV, or download them |
| `/Events/Moderate` | Moderation queue: approve, reject, send back, withdraw |
| `/Events/Moderate/{eventId}/Edit` | Correct an event without changing its status |
| `/Events/Dashboard` | Numbers about the guide |
| `/Events/Export`, `/Events/Export/PrintGuide`, `/Events/Export/Csv` | Export page, printable guide (a web page, not a PDF) and CSV |
| `/Events/Admin/Categories`, `/Events/Admin/Venues` | Categories and shared venues |
| `/Settings#event-guide` | Which event the guide shows, submission window, print limit; saved through `POST /Events/Admin/Settings`. When Events is open: `POST /Events/Admin/Settings/Section` |

API, under `/api/events`:

| Route | Does |
|---|---|
| `GET /events`, `/events/{id}` | Approved events; open to other websites |
| `GET /barrios`, `/barrios/{id}` | Camps with approved events; open to other websites |
| `GET /categories` | Categories in use; open to other websites |
| `GET`, `PUT /preferences` | My excluded categories; Humans pages only |
| `GET /favourites`, `POST`, `DELETE /favourites/{eventId}` | My favourites; Humans pages only |
