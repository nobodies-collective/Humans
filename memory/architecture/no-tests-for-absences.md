---
name: "Don't test, or ask about, what isn't there"
description: "Never write a per-section test asserting a section lacks something (no repo, DbContext, nav property). Repo-wide universal enforcers are exempt."
---

If a doc claims such a pinning test exists, delete the claim. An absence reaches Peter only with a concrete failure attached.

**Allowed, because they test what the code does:** a query returning no rows, a localizer binding check, a denied request against a route (not reading its `[Authorize]` by reflection), which layer may name a vendor SDK, a privacy guard on data the section holds. The repo-wide rules in `tests/Humans.Web.Tests/Architecture/Rules/` stay.

**Why:** the list of absences is endless, and such a test fails only for the person deliberately making that change.
