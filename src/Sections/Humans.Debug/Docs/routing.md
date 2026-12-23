<!-- freshness:triggers
  src/Sections/Humans.Debug/Controllers/**
  src/Sections/Humans.Debug/Mcp/**
  src/Sections/Humans.Debug/Section.cs
-->
<!-- freshness:flag-on-change
  The pages and actions of Debug: review when a route or tool is added, renamed or removed.
-->

# Debug routes

Who may use them: [authorization](authorization.md).

| Page | Shows |
|------|-------|
| `/Debug/Logs?minLevel=` | Recent warnings and errors |
| `/Debug/HttpErrors` | [Recent failed requests](features/http-errors.md) |
| `/Debug/ClientStats` | [Visitors' devices and response codes](features/client-stats.md) |
| `/Debug/Configuration` | Every setting, whether it is set, and how to obtain each credential |
| `/Debug/Database` | Server, size, tables and indexes |
| `/Debug/DbStats`, `/Debug/CacheStats` | Queries, and use of what is held in memory |
| `/Debug/Timings` | Measured operations, most time spent first |
| `/Debug/Sections` | Every section with its tables, contracts and dependencies |
| `/Debug/Users` | Every account, merged ones included, with ticket, consent review and marketing choice |
| `/Debug/Backfills` | [Backfills](features/backfills.md) and their pending rows |
| `/Debug/DbVersion` | Migration status as JSON |
| `/api/backfills` | Backfill counts as JSON |

| Action (POST) | Does |
|---------------|------|
| `/Debug/Backfills/Apply` | Applies one backfill |
| `/Debug/DbStats/Reset`, `/Debug/CacheStats/Reset` | Starts the counters again; what is held in memory stays |

The agent tool `logs` reads the same log, grouped by message. With `at` it returns one second in full, traces included.
