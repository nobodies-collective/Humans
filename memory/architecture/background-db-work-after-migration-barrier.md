---
name: "Background database work starts after migrations"
description: "DB-touching background workers (timers/pollers/pre-warmers) must arm in `IHostedService.StartAsync`, never a constructor `Timer` or eager pre-`app.Run()` `GetRequiredService`."
---

Register the worker with `AddHostedService`; if it is also injected as a singleton, point the hosted registration at the same instance. Arm timers in `StartAsync`, stop them in `StopAsync`, dispose in `Dispose`.

**Why:** migrations finish before any `StartAsync` runs. A timer armed in a constructor escapes that barrier and queries a schema that isn't migrated yet, which looks like impossible schema drift.
