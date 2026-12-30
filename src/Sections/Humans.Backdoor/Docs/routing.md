<!-- freshness:triggers
  src/Sections/Humans.Backdoor/Controllers/**
  src/Sections/Humans.Backdoor/Section.cs
-->
<!-- freshness:flag-on-change
  The routes and answers of the Backdoor API, a contract with people's tooling: review when a route, a parameter or a status code changes.
-->

# Backdoor routes

Who may use them: [Backdoor.md](Backdoor.md#actors--roles) and [authorization](authorization.md).

## API

Under `/api/backdoor`, with the key in the `X-Api-Key` header. Everything is GET unless it says otherwise.

| Route | Gives |
|-------|-------|
| `/logs` | The latest warnings and errors, from memory |
| `/agent/conversations`, `/{id}`, `/{id}/messages` | Conversations with the agent |
| `/issues`, `/{id}`, `/{id}/comments` | The owner's issue queue, one issue with its thread, its comments |
| `/issues/{id}/screenshot` | The screenshot |
| `POST /issues`, `POST /issues/{id}/comments` | Creates an issue for a named reporter; adds a comment |
| `PATCH /issues/{id}/status`, `/assignee`, `/section`, `/github-issue` | Changes that one field |
| `/surveys`, `/{id}`, `/{id}/responses?format=&since=`, `/{id}/aggregates` | Surveys, their questions, answers and totals |
| `/store/order-lines?year=`, `/store/payments?year=` | A year's order lines and settled payments; refunds are negative |
| `/store/order-history?year=` | A year's changes to orders |
| `/finance/expense-reports?year=&status=`, `/{id}`, `/{id}/attachments/{attachmentId}` | The owner's review queue, one report, one file |
| `/finance/creditor-accounts`, `/{num}/ledger` | What the association owes, per account |
| `/finance/category-map`, `/sepa-transfers`, `/expense-recon?year=`, `/holded-sync` | Holded accounts per budget category, payouts, expenses against Holded, documents and their sync |
| `/notifications` | The owner's unread notifications and counters; reading marks nothing as read |
| `POST /tasks/bulk` | Loads a set of tasks, or only checks it with `dryRun` |

| Answer | Means |
|--------|-------|
| 400 | A missing or malformed field. For a bulk load also an unknown field, so a misspelt `dryRun` never loads for real |
| 401 | No key, or one that does not work; nothing says which |
| 403 | A good key whose owner may not do this. An expense report outside the owner's view is a 403; an issue outside it is a 404 |
| 404 | Not found, or an issue outside the owner's queues |
| 422 | Refused by a rule, with the reason; a bulk load lists every problem at once |
| 503 | The notifications could not all be read; try again |

Loading the same tasks twice creates them twice.

## MCP and sign-in

| Route | Does |
|-------|------|
| `/mcp` | The MCP endpoint. A browser gets a page on how to connect an app instead |
| `POST /api/backdoor/uploads/{link}` | Takes one file, as form field `file`, for the person the `upload_links` tool made the link for. No key or sign-in: the link is both. Answers in plain text: 200 with the upload id, 404 for a link that does not work, 409 for one already used, 400 without a file, 413 over 25 MB, 422 when 20 uploads already wait |
| `/api/backdoor/oauth/token` | Gives an app its tokens; PKCE required |
| `/.well-known/oauth-protected-resource`, `/oauth-authorization-server`, `/openid-configuration`, `/jwks` | Tell an app where to sign in |

## Pages

| Route | Does |
|-------|------|
| `/Backdoor` | Keys and connected apps; "Connected apps" only, for members without a key |
| `POST /Backdoor/Create`, `/{id}/Rotate`, `/{id}/Revoke` | Makes, rotates or revokes a key |
| `POST /Backdoor/Connections/{id}/Revoke` | Disconnects an app |
| `/Backdoor/OAuth/Authorize` | Asks the person to allow or refuse an app |
