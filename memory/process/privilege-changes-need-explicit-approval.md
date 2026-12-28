---
name: "Granting capability needs Peter's yes first"
description: "HARD RULE. Any change granting users new/elevated capability (Drive roles, auth scopes, role/admin grants, allowlist expansions) needs Peter's explicit approval first."
---

Fires on: raising a default permission, widening what a role can see or do, lowering an `[Authorize]` requirement, a wider CORS list, an override switch, any bypass. Ask before planning or dispatching: "This grants <who> the ability to <what> on <which resources>. Confirm?" Only an explicit yes counts. A worker that finds one mid-task stops and reports.

**Why:** a small "bug fix" once shipped delete rights on shared Drive content to every team member. Judge by what it grants, not by its size.
