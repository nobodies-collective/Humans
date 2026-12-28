---
name: "Log expected problems too, at Warning"
description: "When logging an expected/user-driven failure, use LogWarning and drop the exception object — LogInformation is invisible in prod."
---

Validation failures, guardrail refusals and aborted requests still get a log line. Keep `LogWarning`, drop the exception argument (no stack trace), and include the reason:

```csharp
_logger.LogWarning("Rejected email add for user {UserId}: {Reason}", user.Id, ex.Message);
```

Never delete the call or go below Warning; "remove the log warning" in an issue means remove its exception argument. Only a successful no-op may skip logging.

**Why:** the production log viewer shows Warning and above, and the record answers "is this happening more than usual?"
