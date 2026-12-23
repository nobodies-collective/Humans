---
name: "Guard only states the app can produce"
description: "Adding a guard, validation or fallback: only for a state the app can actually produce, checked once where it is owned — never per call site or for malformed admin settings."
---

Before adding a check, name what produces the state. Nothing does: no check.

- `GetUserInfoAsync` resolves merged ids and never returns an erased account: check null, never `IsTombstone`. `GetUserInfosAsync` keeps erased rows, so code acting on those people checks it.
- Behind `[Authorize]`, take `CurrentUserId` and don't re-check it.
- A malformed admin setting needs no tolerance: let the call fail and log.
- No duplicate, range or date guards nobody asked for.

**Why:** each copied check is a rule someone must keep true.
