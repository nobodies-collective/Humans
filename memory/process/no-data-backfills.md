---
name: "Migrations never change data"
description: "HARD RULE. No data SQL in EF migrations or autonomous backfills. Admins review and confirm bulk repairs. Only retired handovers run at startup on other deployments."
---

No `UPDATE`, `INSERT` or `DELETE` in a migration, no "run this once after deploy", no job that fixes rows unseen. Don't propose a backfill beside a new invariant: enforce it on new writes, show existing violations on a page, stop.

When Peter asks for a bulk fix, register it (`ISectionHandovers` where SQL can express it, otherwise `ISectionBackfills`) so `/Debug/Backfills` lists every row before an admin applies it. Never build a screen per section.

**Why:** a write at deploy can't be reviewed and leaves no trail. Steps: [database-changes.md](../../docs/architecture/database-changes.md#moving-data-from-an-old-place-to-a-new-one).
