---
name: camp-lead-is-camp-level
description: "Anything touching camp leads: a camp lead belongs to the camp, not a season. Never scope lead authority to a season or ask whether it should be."
---

A camp lead is the camp's lead, full stop. They own the camp, including its physical structure; the role sits on the camp, not on a season, and does not roll over year to year. Never scope lead authority (`Camp.Manage`, edit, members, roles) to a season.

**Why:** Peter, 2026-12-21, after being asked twice whether past-season leads should keep access: "It's at the camp level, not at the season level."

**How to apply:** Today the data stores the lead as a per-season `CampRoleAssignment`; until nobodies-collective/Humans#1451 moves it onto the camp, treat a lead of any season as the camp's lead (`CampInfo.IsLead`). Don't ask Peter which season's leads count. Season-scoped camp roles other than Lead stay per season.
