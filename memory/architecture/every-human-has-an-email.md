---
name: "Every human has an email address"
description: "HARD RULE — every human has an email, period. Never design for, defend against, or file findings about an emailless user; treat a no-email code path as unreachable."
---

Write no "what if they have no email" branch, warning or fallback, and close any review finding that supposes one. Leave existing branches alone; don't sweep them.

**Why:** sign-in is Google or a magic link, so an account can't exist without a working address.

Bounces, suppression and send failures are real and stay in scope.
