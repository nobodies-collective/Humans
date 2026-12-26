---
name: "Demo data lives in its own project"
description: "Adding data or a UI state worth seeing on a filled site: make it in tests/Humans.DemoData. No demo or fixture code in a section."
---

New data, or a new state a page shows, goes into the scenes of [`tests/Humans.DemoData`](../../tests/Humans.DemoData/README.md), one folder per area. Its people make it through the section's own pages and services.

- Never add demo code, a planned id or an actor overload to a section for it. It may see a section's internals.
- A state that no page or service can make any more doesn't belong in it.

**Why:** the app stays free of invented people, and a change that breaks a real workflow breaks a scene.
