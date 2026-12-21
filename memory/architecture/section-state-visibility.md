---
name: "A section shows its own state to its admins"
description: "A section holding config, mappings, sync state or external-account maps owns an admin page showing it. Hidden state that can break a user path is a gap."
---

Adding a mapping, flag, sync cursor or external id: the same PR shows it on that section's admin page, with broken rows (orphaned, retired, unmatched, never synced) called out. Fixing a bug caused by hidden state: that page is part of the fix. Read-only is enough. A section shows only its own state. `/Debug/*` is for developer diagnostics, not this.

**Why:** a failure only the database can explain can't be fixed by the admin who owns it. `/Finance/HoldedAccounts` is the bar.
