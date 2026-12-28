---
name: "Stop rather than use data that may be wrong"
description: "When an authoritative source (Holded, a live list, a mirror) can't be read, stop or report unavailable; never fall back to a stored copy or guess that may be wrong."
---

A read that fails or returns "unavailable" ends the operation with an explicit state, a log line, and the reason shown to whoever hit it. A silent empty page is not a stop.

Never write `primary ?? storedCopy` for data whose authority is elsewhere. A stored copy may be shown labelled "last known", but never decides anything. Don't add a fallback to quiet a reviewer.

**Why:** a stopped process is visible; wrong output looks healthy.
