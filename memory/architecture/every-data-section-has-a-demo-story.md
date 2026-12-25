---
name: "Every section with data has a demo story"
description: "Adding a section with a DbContext, or data/a UI state to one: add it to its IDemoStory, or carry [assembly: NoDemoStory(\"reason\")]; people, teams, events, shifts, budget and tickets go in tests/Humans.DemoData instead."
---

Demo data is moving out of the app into [`tests/Humans.DemoData`](../../tests/Humans.DemoData/README.md). **People, teams, events, shifts, budget and tickets are there already:** new data and states of theirs go into its scenes, and their stories in the app get nothing new. Until the other areas move:

A section that owns a `DbContext` registers an `IDemoStory` with `services.AddDemoStory<T>(configuration)`, or carries `[assembly: NoDemoStory("reason")]`. New data or a new visible state goes into the story.

- Call the section's own write verbs as a cast member; wrap each row in `IDemoWorld.EnsureAsync`; list needed stories in `After`.
- `RetireAsync` ends rows only through actions the app already has. Never add a delete verb for the demo.
- Never touch rows the demo didn't make, or a live host's settings or active event.

**Why:** test hosts need realistic data that can be topped up and reset safely.
