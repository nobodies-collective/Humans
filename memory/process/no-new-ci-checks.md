---
name: "Never propose a new CI check"
description: "HARD RULE. Never propose or add CI checks, build gates, or workflow steps — builds are already too slow. Report the finding and stop; Peter decides what's automated."
---

Not as a recommendation, a "worth considering", or a line in a report. Fix this instance, note it, move on. If the finding comes from a migration in progress, finishing the migration is the fix.

**Why:** each gate taxes every PR forever, and much of what one would catch is passing churn.
