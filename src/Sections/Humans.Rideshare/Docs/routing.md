<!-- freshness:triggers
  src/Sections/Humans.Rideshare/Controllers/**
-->
<!-- freshness:flag-on-change
  The pages and actions of Rideshare: review when a route is added, renamed or removed.
-->

# Rideshare routes

Who may use them: [authorization](authorization.md). Every route is under `/Rideshare`, except the map's data.

| Page | Shows |
|------|-------|
| `/?date=&direction=` | The board: rides with room and open requests |
| `/Offer?id=`, `/Request?id=` | Form for a new or existing ride or request |
| `/Mine` | The member's own rides, requests and interests |
| `/Admin` | Destination, travel dates and the season's numbers |
| `/Admin/Day?date=` | Every ride on a day, cancelled ones too, with accepted riders |
| `/api/rideshare/board?date=&direction=` | The board as map data (GeoJSON) |

| Action (POST) | Does |
|---------------|------|
| `/Offer`, `/Request` | Saves a ride or request |
| `/Offer/{id}/Cancel`, `/Request/{id}/Cancel` | Cancels it |
| `/Interest` | Asks for seats, or answers a request with a ride |
| `/Interest/{id}/Accept`, `/Decline`, `/Withdraw` | Answers or withdraws |
| `/Admin` | Saves the destination and travel dates |
