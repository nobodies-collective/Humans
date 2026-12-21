---
name: "GDPR is a set of features, not a review lens"
description: "HARD RULE. Our own in-process code reading personal data is never a GDPR finding. GDPR here means the consent gates, export, erasure, and anything leaving the system."
---

Personal data moving between our own services, caches and snapshots is not a data-protection event. Never raise "this caller gets more personal data than it needs" as a finding, a caveat or supporting evidence. Argue a boundary on width or ownership instead.

**In scope:** consent gates, an export contributor and deletion path for new personal data, and anything that leaves the system: a download, an email, a third-party call, a log line.

**Why:** the features are load-bearing; the lens only produces noise.
