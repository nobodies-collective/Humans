---
name: "Exports of personal data are audited"
description: "HARD RULE. Every bulk export or download of personal data writes an audit entry (actor, what, row count) and carries the narrowest role; adding one is Peter's decision first."
---

Put the audit call in the service that builds the rows, beside the filter, so every caller pays it. Export only the columns the recipient asked for. Before adding an export, get Peter's call on columns, role, and whether it should exist at all.

**Why:** a download leaves the system, and the Board must be able to see it happened. Existing unaudited exports are debt, not precedent.

Example: `TicketQueryService.GetDonationExportDataAsync`.
