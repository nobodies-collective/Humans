---
name: "Per-event data is keyed by the event id"
description: "When a table or setting belongs to one event (season, rota, guide entry, placement, order), key it by the Settings event id, never by a year."
---

Carry `EventSettingsInfo.Id`; the current event is `ISettingsService.GetActiveEventSettings`. Keep no section-local "current year" or "open seasons" list. A year shown to people comes from the event's gate opening date.

**Why:** one year can hold several events, and a year-keyed section drifts from the event settings.

Existing year-keyed tables are debt being re-keyed; don't copy them.
