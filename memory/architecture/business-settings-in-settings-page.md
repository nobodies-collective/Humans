---
name: "A value an admin decides lives on the Settings page"
description: "A value an admin may need to change (account number, threshold, id mapping) goes in the owning section's table and a /Settings tab, never an appsettings key."
---

Store it in the owning section's own settings table, edited on a `/Settings` tab contributed through `ISectionSettings`, gated on the section's Manage policy, with an audit entry per save. An account choice is a picker over the Holded chart, never a typed number. An error about an unset value names the tab.

Configuration is only for infrastructure: secrets, API keys, base URLs, connection strings, call budgets.

**Why:** a config key needs a deploy to change, hides from the person who owns the value, and leaves no trail.
