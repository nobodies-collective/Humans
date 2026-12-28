---
name: "Service tests inherit a harness"
description: "Users' service tests inherit `ServiceTestHarness` (Db, Clock, Cache, `NewDbBackedUserService`) instead of hand-rolled scaffolding — other sections copy the shape locally."
---

Users' harness is `tests/Humans.Users.Tests/Infrastructure/ServiceTestHarness.cs`; other test projects can't reference it. Every other section has its own trimmed `<Section>TestHarness` under `tests/Humans.<Section>.Tests/Infrastructure/`. Match that shape and declare no local db, clock or cache.

Test-local: the service under test, its substitutes, service-specific seeders. Capture `NewDbBackedUserService()` in a local before another `.Returns(...)` ([why](nsubstitute-no-nested-substitute-factories.md)).

**Why:** dozens of classes had repeated the same constructor and seeders.
