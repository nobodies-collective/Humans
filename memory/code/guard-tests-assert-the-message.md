---
name: "A guard test must fail when its guard is deleted"
description: "A test pinning a guard clause must assert its message or use an input no sibling path can reach — a type-only `Assert.Throws` still passes with the guard deleted."
---

Assert the guard's message, or something only that guard sets, or pick an input that passes every other validation. In review, ask of each `Assert.Throws<T>` which other line in the method also throws `T`.

**Why:** guards in one method usually throw the same type, so with the guard gone the next one throws instead and the suite stays green.
