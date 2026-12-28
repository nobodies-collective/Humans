<!-- freshness:triggers
  src/Sections/Humans.Workgroups/Controllers/**
-->
<!-- freshness:flag-on-change
  The Workgroups routes: review when a page or action is added, moved or removed.
-->

# Workgroups routes

Who may use them: [authorization](authorization.md). `{slug}` also accepts the group's id.

| Page | Shows |
|------|-------|
| `/Workgroups` | The register: active, waiting and ended groups |
| `/Workgroups/Apply` | The application form |
| `/Workgroups/{slug}` | A group's page. For the Board and Admins it also has the decision forms, the budget and the email address |
| `/Workgroups/{slug}/Edit` | The group's register entry |
| `/Workgroups/{slug}/Documents/*` | Documents and their comments |
| `/Workgroups/Admin` | What waits for the Board, registering an existing group, and the main Drive folder |

| Action (POST) | Does |
|------|-------|
| `/Workgroups/{slug}/Join`, `/Leave` | Ask to join; leave, or withdraw the request |
| `/Workgroups/{slug}/Members/*` | Approve, decline or add somebody |
| `/Workgroups/{slug}/Coordinators` | Change the coordinators |
| `/Workgroups/{slug}/RequestStatus` | The Board asks for an update |
| `/Workgroups/{slug}/Meetings/*`, `/Log/*`, `/Comments/*` | Write meetings, history entries and answers to comments |
| `/Workgroups/{slug}/Done` | Members end the group |
| `/Workgroups/Admin/*` | The Board's decisions, budget included |
