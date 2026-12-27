---
name: "Reuse before adding surface"
description: "Before adding any new file, public type, service/repo method, DTO, helper, or DI registration, audit existing owners and prefer reuse; public surface needs Peter's approval."
---

1. Find the owner and its closest existing method, type or view.
2. Compose at the caller: `GetAllAsync()` plus a `.Where(…)` beats a new method.
3. Extract shared code only for several live callers with one obvious owner.
4. Still need it? Name what you rejected and why, and ask Peter before adding public or interface surface.

On a screen, reuse never excuses ugly ([`DESIGN.md`](../../docs/design/DESIGN.md#use-what-exists)).

Pre-approved shapes: [debt-sweep D1 and D2](../../.claude/skills/debt-sweep/SKILL.md#standing-policy-d1d14). Needing approval means ask for the smallest version, never silently drop the feature. Decline review-bot requests for new methods with this reason.
