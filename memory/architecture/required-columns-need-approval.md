---
name: "Every new column on an existing table is nullable"
description: "HARD RULE. Every new column on an existing table is nullable — never propose or ask about NOT NULL there; only Peter initiates one. New tables may have required columns."
---

Make a new column on an existing table nullable and handle "absent" in code. Don't propose, offer or ask about `NOT NULL` there. A completely new table can have required columns from the start.

**Why:** a required column makes EF scaffold a physical default for old rows that the model never declares, so database and model silently disagree from then on.

If Peter asks for one, declare the default in the model too: [database-changes.md](../../docs/architecture/database-changes.md#generating-a-migration).
