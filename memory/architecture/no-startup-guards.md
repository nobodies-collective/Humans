---
name: "The application always starts"
description: "HARD RULE. Always boot. Never throw or skip registration on preflight. Use runtime or admin repair. Only the database update chain can halt startup to protect data."
---

Never add a boot-time check that throws, exits or refuses to register a service because data or configuration is wrong. Handle it at runtime (skip, log, return empty), give an admin a repair button, or fix the schema with a generated migration.

**Why:** a booted app can be repaired from inside; one that won't boot is an outage.

**The one exception:** a failed migration or retired handover stops start-up on a fixed "stopped" page, because going on would drop data that was never copied ([database-changes.md](../../docs/architecture/database-changes.md#other-deployments)). Build-time architecture tests are fine.
