<!-- freshness:triggers
  src/Sections/Humans.Backdoor/**
  src/Sections/Humans.Teams/Mcp/**
  src/Sections/Humans.Roles/Mcp/**
  src/Sections/Humans.Shifts/Mcp/**
  src/Sections/Humans.Expenses/Mcp/**
-->
<!-- freshness:flag-on-change
  MCP connection journeys: API-key setup, Sign in with Humans approval, connection checks and revocation. Functional rules live in Backdoor.md.
-->

# Backdoor MCP connection use cases

An MCP connection lets an agent discover and call the tools a human may use, rather than requiring the human to describe every REST route. Each call acts with that human's access.

[Backdoor.md](../Backdoor.md) owns endpoint authentication, tool authorization, OAuth, token and connection storage, lifetimes, audit and GDPR rules. Each section owns the behavior of its tools.

## Connect tooling with a key

As an eligible API-key owner, I want to configure my tool with the MCP address and my key so it can discover the operations available to me.

## Connect an app

As a human eligible to connect an app, I want to use Sign in with Humans so I can connect Claude, Claude Code, Codex or another app without creating an API key.

The connection journey is:

1. Open the Connected apps/API keys page and add the displayed MCP address to the app (a custom connector in Claude; `codex mcp add` and `codex mcp login` in Codex); nothing else to type. Apps that only offer automatic registration (DCR), such as Cursor today, cannot connect.
2. Sign in to Humans when the authorization tab opens.
3. Review the app and return address, then allow or deny the connection. Approve only a sign-in you started yourself.
4. Return to the app and use the tools it may find.

## Find and run a tool

As a connected agent, I want to find the tools my human may use without carrying all of them in my context, so I can work with Humans however many tools it grows.

1. `tools/list` shows only the gateway, and the server's instructions say to start with `find_tools`.
2. `find_tools` with a few words (or none) answers a table of the tools I may use: name, read or write, and what each does.
3. `describe_tool` gives the arguments of one or more tools (names separated by spaces) as tables.
4. `read` runs a read tool and `write` a write tool, with the tool's name and its arguments; my app may ask my human before a write.
5. Results come back as Markdown: a table for a list, `key: value` lines for one record.

## Prepare a department

Start by asking the connected agent to list the teams, roles and shifts you manage. Each read tool accepts `managed=true` to find where you can work, even before a department has any roles or rotas. Access can differ across the three areas.

| Area | Inspect with `read` | Change with `write` |
|---|---|---|
| [Teams](../../../Humans.Teams/Docs/features/department-planning-mcp.md) | `teams` lists the directory. Use `team` for the page and sub-teams. | `team_manage` updates page text and links. Admins can add a team or edit its name and description. |
| [Roles](../../../Humans.Roles/Docs/features/mcp-planning.md) | `roles` shows vacancies by `owner` and details by `id`. | `role_manage` adds or edits descriptions, slots, priorities, period, annual hours and visibility. |
| [Shifts](../../../Humans.Shifts/Docs/features/shift-management.md#planning-with-an-agent-mcp) | `shifts` shows the active event, rotas and staffing gaps. Use `team` and `rota` for a schedule. | `shift_manage` adds or edits rotas and shifts, and previews or generates a daily schedule. |

For a first pass, try asking the agent to “Read our Gate department page, roles and rotas. Find missing descriptions, estimates and understaffed shifts. Show me proposed edits before writing anything.”

New roles and rotas start hidden. Use `hidden=false` to publish them. Changes to live pages, roles and shifts take effect immediately. Only shift generation has a built-in preview. The tools do not appoint people, change permissions or delete records.

For example, use `find_tools`, then `describe_tool` and `read` to check the selected team's current page. If the manager has lost access since discovery, the target check must refuse their `write`. Read again before proposing an edit to another team. A proposed edit shown in chat has no effect until a write succeeds.

For `shift_manage`, preview a two-day schedule. The response describes what would be created without recording a write audit. If a proposed slot already exists when generating the range, the entire range is rejected. Read the rota again and adjust the dates before trying again.

## Send a file

As a connected agent, I want to give a tool a file from my machine, though MCP carries only text.

1. `read upload_links` (with `count` for several) answers one command per file: `curl -sS -F file=@PATH <link>`, and the upload id it will have.
2. I run the command with the file's path within 15 minutes. Humans keeps the file in my human's waiting area and answers with the id.
3. I pass the id as `upload` to a tool that takes one, within the hour. That tool checks the file by its own rules and stores it.

A file no tool takes is deleted after an hour. A link takes one file; for another, get another link. A file a tool refuses stays waiting.

## Prepare an expense report

As a member, I want my agent to prepare my expense report so I only have to check it and press Submit.

`read my_expense_reports` lists my reports and the accounts and pre-approvals a new one can book to; `my_expense_report` shows one with its lines and files. `write my_expense_draft` creates a draft, adds, edits and removes lines, and attaches or removes a line's receipt. It works on my own drafts only and cannot submit: [Expenses](../../../Humans.Expenses/Docs/features/mcp-drafts.md).

## Open the address in a browser

As a person who pastes the MCP address into a browser, I want to be told it is for AI apps and how to add it to Claude, Claude Code or Codex, without signing in. Only a request asking for HTML gets this page; MCP clients are unaffected.

## Check the connection

As an Admin or Board member using `hello`, I want to see which Humans server answered and who I am signed in as so I can distinguish production from staging and spot a wrong account.

## Revoke a connection

As a connected human, I want to see and revoke my app connections so I can end an app's access. As an Admin, I want to revoke a connection on someone's behalf when necessary.

## Answers

- A list comes back as a table. One record is `key: value` lines, with a table for each list in it and empty fields left out.
- Nothing found is `Not found.` or `None found.`
- Dates are ISO text. The MCP library writes a NodaTime value as `{}`, so a tool turns it into text itself.
- A missing argument is named in the answer, so the agent can correct itself.

## Adding a tool

- One tool per audience per section, with an `action` argument; never one per button.
- Give it the narrowest policy that admits exactly the people who can do the same in the browser.
- Build the answer from a type that names only allowed fields. Never pass on a `UserInfo` or a service's own type whole, and test that a person with private data returns none of it.
- A search answer has no matched text, which could quote a private field.
- To take a file, accept an `upload` id and read it through `IStagedUploads` (`Humans.Base`). Check type and size by the section's own rules, as its upload form does, and discard the upload once stored.
- Keep descriptions short: the gateway and its instructions may cost 400 tokens and one tool's description 200. Raising a limit, or listing a tool beside the gateway, is Peter's call.
