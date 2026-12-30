<!-- freshness:triggers
  src/Sections/Humans.Backdoor/**
  src/Humans.Web/Authorization/MembershipRequiredFilter.cs
  src/Humans.Web/Authorization/NameRequiredFilter.cs
  src/Sections/Humans.Agent/Contracts/IAgentTranscriptRead.cs
  src/Sections/Humans.Issues/Contracts/IIssueTriage.cs
  src/Sections/Humans.Notifications/Contracts/INotificationInboxRead.cs
  src/Sections/Humans.Surveys/Contracts/ISurveyAnalysisRead.cs
  src/Sections/Humans.Store/Contracts/IStoreAccountingRead.cs
  src/Sections/Humans.Expenses/Contracts/IExpenseReportService.cs
  src/Sections/Humans.Tasks/Contracts/ITaskWrite.cs
  src/Sections/Humans.Finance.Contracts/IFinanceService.cs
  src/Sections/Humans.Holded/Contracts/IHoldedService.cs
  src/Sections/Humans.Budget/Contracts/IBudgetService.cs
  src/Humans.Base/Permissions/IPermissionService.cs
  src/Humans.Base/Permissions/IPermissionLookup.cs
  src/Sections/Humans.Teams.Contracts/ITeamService.cs
  src/Sections/Humans.Store/Contracts/StoreRoles.cs
-->
<!-- freshness:flag-on-change
  Re-read the invariants and routing.md whenever a controller, the key service or the auth filter changes: the routes are a published contract for agents, and the "one key = one human" rule is the whole point of the section.
-->

# Backdoor

## Purpose

Backdoor lets a program act as one named person. A member of the Board can have their tooling read the logs or work the issue queue; any member can connect Claude or another app and ask it about their shifts. Whatever the program does, it does with that person's rights and under that person's name.

**What good looks like.** Every call can be traced to a person. A program sees what its person would see in the browser, minus other people's private data. When someone leaves the Board or is suspended, their programs stop working at once.

**Deliberate choices.** Keys belong to people, never to services, and nobody can read a key back. Members without a managing role connect with "Sign in with Humans" instead of a key. Agents are shown four tools that find and run all the others, so the list stays short however much the app grows.

**Out of scope.** The data itself and the rules for it: each answer comes from the section that owns it, by that section's rules.

## Invariants

- **Backdoor-45.** Every answer comes from the section that owns the data, by that section's rules.
- **Backdoor-1.** A key or a connected app acts as the person it belongs to, with that person's rights.
- **Backdoor-9.** A person is asked every time an app wants to connect, even for an app they approved before.
- **Backdoor-10.** The approval page names the app by its web address, never by the name it claims for itself.
- **Backdoor-21.** A profile read through a key or MCP shows only what all active members can see, also for an Admin.
- **Backdoor-6.** A key is shown once, when it is made; Humans can never show it again.
- **Backdoor-23.** A full IBAN never leaves through a key or an app.
- **Backdoor-46.** An upload link only puts a file in its own person's waiting area; the file does nothing until that person's tool call uses it.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active member | Connects apps; sees and revokes their own connections at `/Backdoor`; has their app send files for a tool to use |
| Someone who manages tasks on a team | The same, and makes, rotates and revokes their own keys; loads tasks with them |
| Board | The same with keys that do not expire, and reads the key API; sees everyone's keys and connections, never a key itself |
| Admin | Everything the Board can, and makes, rotates or revokes anyone's keys and connections |

What a Board or Admin key may read or change:

| Data | Who, among Board and Admin keys |
|------|------|
| Server logs, agent conversations, surveys, Store order lines and payments | All of them |
| Store order history | Those who are also Admin, Store Admin or Finance Admin |
| Finance: creditor accounts and ledgers, category map, SEPA transfers, expense comparison, Holded sync | Those who are also Admin or Finance Admin |
| Expense reports and their attachments | Each owner, the reports they may see in Expenses |
| Issues, read and change | Each owner, the queues they handle |
| Notifications | Each owner, their own unread ones and the counters their roles show |

## Concepts

- The **Backdoor API** is everything under `/api/backdoor/`, reached with a key.
- The **MCP endpoint** is `/mcp`, where an AI app finds and runs tools with a key or a connection.
- A **connection** is one person's Allow for one app.
- A **scope** says who a route or tool is for: Admin and Board, Tasks, or Member. Member never gives a key.
- An **upload link** is an address an app sends one file to, good for 15 minutes. The file is a **staged upload** until a tool takes it.

More words are in the [glossary](CONTEXT.md).

## Triggers

None.

## Architecture

**Owning services:** `BackdoorApiKeyService`, `BackdoorConnectionService`, `StagedUploadService`
**Owned tables:** `backdoor_api_keys`, `backdoor_oauth_connections`, `backdoor_oauth_tokens`
**Caching:** keys, connections and roles are never cached, so a revoke works at once. An app's metadata is kept for an hour.

No section uses Backdoor, and its surface is HTTP: the [routes](routing.md) are a contract with people's tooling. Its one seam is `IStagedUploads` in Base, through which a section's tool takes a file its caller sent.

What the code does on purpose, and a change could easily break:

- Every key route is `[AllowAnonymous]`, so the name and access gates skip it. The eligibility check is all that stops a suspended account.
- A refused key is not revoked. That is what lets it work again when the role returns.
- Rotating saves the old key's end and the new key together, so a failure leaves the old key working.
- The key scheme is never a default sign-in, and it has no display name, or the sign-in page would offer it as a button.
- `ExpiresAt` empty means "no end for an Admin or Board owner", not "never". Its meaning depends on the owner's roles.
- A controller here holds no rule about the data it passes on. A copy would drift from the owning section's rule.
- OpenIddict runs on this section's own stores. Its own would write around the repository and need concurrency tokens.
- Apps cannot register themselves. `humans-claude` stays in code for connections made with it; every other app is known by the address of its metadata, which is fetched under tight limits because a stranger chooses it.
- Discovery must say that metadata addresses are supported and that no secret is needed, or apps try to register and fail.
- A tool filter may only admit or refuse: `find_tools` runs the filters without running the tool.
- `BackdoorApiKeyIssued` stays declared as an audit action although nothing writes it: old entries still use it.
- **A sign-in is made out to this server's MCP address.** A request for any other address is refused.
- **Staged uploads are checked for size only.** Which file types a tool takes is the rule of the section that stores it.
- **Staged uploads sit under `uploads/staged`, which the Shell never serves.** A new staging folder needs the same gate.
- **An unused staged upload is deleted after an hour**, by a job; one past the hour is already invisible to tools.

## Reference

- [Connecting and using MCP](features/mcp.md): the journeys, and how to add a tool
- [Finance read API](features/finance-read-api.md): the journeys
- [Routes](routing.md): every route and how it answers
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
