---
name: "Exceptions are never localized"
description: "No exception carries localization without Peter's approval: no resx text in `throw new`, no resx keys on exception types, no mapping `ex.Message` to resx."
---

Exception text is developer-facing English, logged as is. A refusal a member should read belongs in a result type the controller localizes. A refusal that reaches a member through `ex.Message` is debt for the section's `debt.yml`; don't fix it by translating the exception.

**Why:** mapping message text to a resource couples a service's wording to a controller, so any reword silently falls back to English. Existing code doing it is debt, not precedent.
