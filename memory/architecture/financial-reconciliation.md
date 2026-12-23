---
name: "Money in or out ships with its reconciliation"
description: "Anything that takes or returns money ships with a scheduled per-period reconciliation against the other side's records, with a drill-down to missing, extra, duplicate items."
---

Compare the other side's own list for a period with Humans' records, by counts and totals, with a drill-down naming missing, extra, duplicate and mismatched items. Run it on a schedule, log an error on an imbalance, and give admins a page to research it. A source that can't be read reports an error, never a partial comparison.

**Why:** a payment spans two systems that drift (a lost webhook, a dashboard refund); only comparing them finds it.

Worked example: *Reconciliation* in Tickets' [checkout.md](../../src/Sections/Humans.Tickets/Docs/features/checkout.md).
