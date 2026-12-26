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

"Eligible" means an active account that is an Admin, on the Board, or allowed to manage tasks on some team.

### Keys

- **Backdoor-1.** A key belongs to one person, and everything done with it is done as that person.
- **Backdoor-2.** Only an eligible person can have a key.
- **Backdoor-3.** Humans checks the key owner's access on every call. The key stops working if the owner loses access and works again if they regain it.
- **Backdoor-4.** A key of an Admin or Board member does not expire. Any other key ends 30 days after it was made or rotated.
- **Backdoor-5.** When the owner of a key stops being Admin or Board, a key without an end date ends 30 days after it was made, or at once if it is older.
- **Backdoor-6.** A key is shown once, when it is made; Humans keeps only a fingerprint, and a lost key is rotated.
- **Backdoor-7.** Making, rotating and revoking a key is audited with who did it and whose key it is.

### Sign in with Humans

- **Backdoor-8.** Any active member with their names filled in may connect an app; a connection acts as that person, with their rights.
- **Backdoor-9.** The person is asked every time. Nothing is approved silently, even for an app they approved before.
- **Backdoor-10.** The approval page names the app by its web address, never by the name it claims for itself.
- **Backdoor-11.** A new connection is audited, and the person gets a notice of it.
- **Backdoor-12.** A revoked connection stops at once.
- **Backdoor-13.** An app renews its access within an hour. After 30 days, the person signs in again.
- **Backdoor-14.** A sign-in is made out to this server, and a request for another one is refused.

### What a call may reach

- **Backdoor-15.** A route or tool must say who can use it. If it does not, nobody can use it.
- **Backdoor-16.** Apart from other people's data held back below, a call returns what the same person sees in the browser.
- **Backdoor-17.** A person's tool list holds only tools they may use, and a tool they may not use answers as if it did not exist.
- **Backdoor-18.** A tool that changes something runs only through `write`, and one that only reads only through `read`, so an app can ask its person before a change.
- **Backdoor-19.** Answers follow the [shared rule for unavailable data](../../../../docs/architecture/design-rules.md#unavailable-data).
- **Backdoor-20.** A bulk load of tasks needs the right to manage tasks on every team it names, or nothing is loaded.

### Other people's data

- **Backdoor-21.** Through MCP a person is a burner name, an id, their public profile text and the contact details they show to all active members. Private contact details, emails, legal name, birthday, health and emergency contact never leave, for Admin either. There are two exceptions: the finance tools `holded_accounts`, `sepa_transfers` and `creditor_ledger` give the legal name Holded holds, and logs follow Backdoor-29.
- **Backdoor-22.** The key API holds back the same, except where the work needs it: the reporter's email on an issue, the payee's name on an expense report, and for finance admins the names Holded holds, with a creditor's email, phone, address and tax code on their ledger. Logs follow Backdoor-29.
- **Backdoor-29.** Board and Admin get the server logs as written, personal data included, through the `logs` tool and the key API as on `/Debug/Logs`. Only passwords, secrets and calendar feed tokens are hidden.
- **Backdoor-23.** The API shows only masked IBANs. The full number stays out of fields, text and filenames.
- **Backdoor-24.** Answers to a closed secret ballot leave without names or times.
- **Backdoor-25.** The audit entry for a survey-answer or Store order-history export names the key’s owner.

### Personal data

- **Backdoor-26.** A data export lists the person's keys and connections, never the key or its fingerprint.
- **Backdoor-27.** Erasing a person deletes their keys and connections; a key they made or revoked for someone else stays, without their name.
- **Backdoor-28.** A merge moves keys to the surviving account and revokes connections, so the person connects again.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Any active member | Connects apps; sees and revokes their own connections at `/Backdoor` |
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

## Negative Access Rules

- A member who only connects apps **cannot** be given a key, by Admin either.
- Someone who may not connect an app **cannot** open `/Backdoor` or approve a connection.
- The Board **cannot** make, rotate or revoke someone else's key.
- Nobody, its owner included, **can** see a key again after it was made.
- A tasks manager's key **cannot** reach anything but the bulk load of tasks.
- Being signed in to Humans in a browser **cannot** open the API or the MCP endpoint.
- A call with both a key and a sign-in **cannot** get in, so two people's rights never mix.
- A missing, unknown, revoked and expired key **cannot** be told apart: all get the same refusal.
- An agent **cannot** call a tool by name without the four listed ones.

## Concepts

- The **Backdoor API** is everything under `/api/backdoor/`, reached with a key.
- The **MCP endpoint** is `/mcp`, where an AI app finds and runs tools with a key or a connection.
- A **connection** is one person's Allow for one app.
- A **scope** says who a route or tool is for: Admin and Board, Tasks, or Member. Member never gives a key.

More words are in the [glossary](CONTEXT.md).

## Triggers

- **Key made or rotated:** the new key is shown once, and an audit entry is written.
- **Connection approved:** a notice to the person, and an audit entry.
- **Connection revoked:** its app is locked out, and an audit entry is written.
- **Daily (03:40):** spent sign-ins older than a day are cleaned up.

## Architecture

**Owning services:** `BackdoorApiKeyService`, `BackdoorConnectionService`
**Owned tables:** `backdoor_api_keys`, `backdoor_oauth_connections`, `backdoor_oauth_tokens`
**Caching:** keys, connections and roles are never cached, so a revoke works at once. An app's metadata is kept for an hour.

No section uses Backdoor, and it has no public interface: its surface is HTTP. The [routes](routing.md) are a contract with people's tooling.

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

## Reference

- [Connecting and using MCP](features/mcp.md): the journeys, and how to add a tool
- [Finance read API](features/finance-read-api.md): the journeys
- [Routes](routing.md): every route and how it answers
- [Data model](data-model.md): tables and fields
- [Authorization](authorization.md): who may call what
- [Data access](data-access.md): which service uses which table and which other sections
