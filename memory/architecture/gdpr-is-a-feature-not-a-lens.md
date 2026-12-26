---
name: "GDPR is a set of features, not a review lens"
description: "HARD RULE. Our code reading, logging or tracing personal data is never a GDPR finding; never trim a log for it. GDPR is consent, export, erasure, audit, what leaves the system."
---

Personal data moving between our own services, caches and snapshots is not a data-protection event. Never raise "this caller gets more personal data than it needs" as a finding, a caveat or supporting evidence. Argue a boundary on width or ownership instead.

**Logs and traces are admin only.** Personal data belongs in them. Never cut, redact or turn off a log line or trace without Peter's say-so; only secrets stay out.

**In scope:** consent gates, an export contributor and deletion path for new personal data, audit entries (a member's export includes them), and anything that leaves the system: a download, an email, a third-party call.

**Why:** the features are load-bearing; the lens only produces noise, and a trimmed log makes production harder to fix.
