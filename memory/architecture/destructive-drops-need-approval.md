---
name: "Dropping stored data needs Peter's approval, per case"
description: "HARD RULE. Dropping a DB column, table, index or persisted file needs a written case, evidence of no readers, and Peter's per-case approval. Code deletions are exempt."
---

Every drop needs a written description, history-wide evidence that it holds nothing in use, Peter's written yes for that drop, and its own PR. An LLM never approves its own drop or stretches an earlier approval.

**Standing approval:** production reporting a registered backfill `done: true` approves dropping the legacy column or table that backfill replaced, once its retirement PR is deployed. Nothing else does.

**Why:** a column dead in today's code can still hold rows a past release wrote.

The gate, upgrade safety for other deployments, and the approval ledger: [database-changes.md](../../docs/architecture/database-changes.md#dropping-something-the-gate).
