<!-- freshness:triggers
  src/Humans.Base/Interfaces/IClientStatsTracker.cs
  src/Humans.Base/Interfaces/IHttpStatusTracker.cs
  src/Humans.Web/Services/ClientStatsTracker.cs
  src/Humans.Web/Services/HttpStatusTracker.cs
  src/Humans.Web/Services/UserAgentClassifier.cs
  src/Humans.Web/Middleware/ClientStatsMiddleware.cs
  src/Sections/Humans.Debug/**
  src/Humans.Web/wwwroot/js/client-metrics.js
  src/Humans.Web/Program.cs
-->
<!-- freshness:flag-on-change
  In-memory/reset-on-restart guarantee, the beacon anonymity contract, the
  page-view gate (GET + 2xx/3xx + text/html), cardinality bounds (soft cap),
  and the MeterListener's passive relationship to the OTel export — review when
  any of these change.
-->

# Client Stats (Debug)

Board and Admin use this screen to understand visitor devices and response health without a separate analytics tool. The rules are in [Debug.md](../Debug.md#invariants).

## User Stories

### US-CS.1: Inspect the client mix

As an operator, I want ranked operating-system, browser, device, crawler and screen-resolution summaries so I can see what visitors use. The screen identifies its reporting window as since process start.

### US-CS.2: Inspect the status-code mix

As an operator, I want response-code counts so I can spot an error spike. I can open [HTTP Errors](http-errors.md) when I need individual requests rather than totals.

### US-CS.3: Measure browser resolution

As an operator, I want browser-reported resolution rather than a guess from request headers, without identifying or tracking visitors.

## What is counted

- **Devices** come from successful page views only, not images, data or failed forms. Bots are counted apart.
- **Screen sizes** are sent by the browser once per session: width and height and nothing else. After about 200 different sizes the rest is counted as Other.
- **Response codes** cover every response. The count here can be higher than on [HTTP Errors](http-errors.md), because some requests are refused before Humans sees them.

Everything is counted in memory and starts again when the app restarts.

## Related Features

[Active-user metrics](../../../../../docs/features/global/active-user-metrics.md) provides the separate activity view.
