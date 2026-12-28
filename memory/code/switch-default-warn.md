---
name: "An unknown value in a switch logs a warning"
description: "Use `logger.SwitchDefaultWarn(value)` when a switch falls to default for a genuinely unknown value (new enum member) — skip when the default is deliberately correct."
---

Call it in the `default:` or `_ =>` arm before returning the fallback. A static class with no logger follows `EnumBadgeMap.For`: a private static `Serilog.ILogger`.

**Skip it** when the default throws, is deliberately merged with a named case, is a type-pattern guard expected to miss, or covers an open range rather than an enum.

**Why:** a plausible fallback turns a new enum member into wrong output nobody notices.
