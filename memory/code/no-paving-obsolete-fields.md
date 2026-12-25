---
name: "Migrate to the replacement, not the obsolete member"
description: "When migrating a read/write, switch to the canonical replacement — never carry an `[Obsolete]` field/predicate into new code (e.g. `Profile.IsSuspended` → `State`)."
---

An `[Obsolete]` attribute or its pragma is a stop sign: use the successor in the same change, tests included. Successors: suspension and stub state → `User.State`, `UserInfo.IsSuspended`, `IsStub`; name filled in → `UserInfo.HasRequiredNameFields`; display name → `<vc:human>`. If there is none, ask; don't invent one or suppress the warning.

**Exception:** Identity interop that must use the legacy column.

**Why:** migrations are the only realistic moment to retire a legacy member.
