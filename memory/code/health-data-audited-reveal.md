---
name: "Health data opens behind an audited reveal"
description: "Health data (medical conditions, allergy free text) never renders on a page; it opens behind an audited reveal POST."
---

Never put it in page HTML, search JSON, or a view model or cached read model. The owning section's page shows a reveal button to holders of the narrow policy; the POST writes the audit entry, then returns the text. No other section shows or knows it.

- The member sees every single-person reveal on their own page.
- A working list covering many people writes one entry for the scope, not one per person.

**Why:** Board may look at everything, but each look at health data leaves a trace.

Examples: Users' medical reveal, Cantina's roster reveal.
