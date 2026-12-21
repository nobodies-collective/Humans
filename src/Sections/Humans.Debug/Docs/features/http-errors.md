<!-- freshness:triggers
  src/Humans.Base/Interfaces/IClientStatsTracker.cs
  src/Humans.Web/Services/ClientStatsTracker.cs
  src/Humans.Web/Middleware/ClientStatsMiddleware.cs
  src/Humans.Web/Program.cs
  src/Humans.Web/Services/UserAgentClassifier.cs
  src/Sections/Humans.Debug/**
-->
<!-- freshness:flag-on-change
  The >399 capture predicate, the 499-for-aborted convention, the re-execute
  skip (status-code pages) and re-execute record (exception handler), the 429
  OnRejected hook, buffer capacity / truncation bounds, and the
  in-memory/reset-on-restart guarantee — review when any of these change.
-->

# HTTP Errors (Debug)

Response-code totals alone cannot distinguish bot probes from broken links or member problems. This screen adds recent request detail; The rules are in [Debug.md](../Debug.md#invariants).

## User Stories

### US-HE.1: Attribute error traffic

As a Board member or Admin investigating an error spike, I want to inspect recent requests by time, status, method, URL, IP, authenticated user and client label. I can filter by status and compare the retained requests with lifetime totals, then use that evidence to distinguish scraping from a member-facing failure.

The screen is reachable from the Debug navigation and the [Client Stats](client-stats.md) status panel.

## What is kept

- The latest 1,000 responses with a code above 399: time, code, method, address, IP, signed-in user and browser. They are in memory only and gone after a restart.
- The totals per code go on counting after an entry has dropped out.
- A request the visitor broke off is recorded as 499, except profile pictures for a signed-in member, which is ordinary browsing.
- A refused address under a private upload folder is recorded without the file name.
