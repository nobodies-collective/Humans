<!-- freshness:triggers
  .github/workflows/_unit-tests.yml
  .github/workflows/deploy-qa.yml
  .github/workflows/integration.yml
  tests/xunit.runner.json
  tests/Humans.Integration.Tests/Infrastructure/HumansWebApplicationFactory.cs
  tests/Humans.Integration.Tests/Infrastructure/HumansTestDatabase.cs
  tests/Humans.Integration.Tests/Infrastructure/IntegrationTestBase.cs
-->
<!-- freshness:flag-on-change
  CI test filtering, how integration tests get their database and app, and the failing-test policy. Review when the test workflows, xunit config, or integration test fixtures change.
-->

# Test System Reliability

How the tests stay a signal you can trust, and why they are built this way. The rebuild that got here is finished (nobodies-collective/Humans#761).

## Two kinds of tests

- **Section tests** (`tests/Humans.<Section>.Tests`) use an in-memory database and run on every PR. That database doesn't check foreign keys, unique indexes or required columns, and it runs queries Postgres can't translate. Accepted (nobodies-collective/Humans#766): when a rule depends on the real database, prove it with an integration test.
- **Integration tests** (`tests/Humans.Integration.Tests`) run the whole app against a real Postgres in Docker. When CI runs them, and how to run them yourself: [`build.md`, *Operations*](../architecture/build.md#operations).

## Every integration test gets its own database and app

- `HumansTestDatabase` starts one Postgres container for the run and migrates one template database by booting the app once.
- `IntegrationTestBase` copies the template and boots a new app on the copy for each test, then drops both.

So no test can see another test's rows, and test classes can run in parallel. `DatabaseIsolationTests` guards this. When it landed (nobodies-collective/Humans#983), a copy took 33–59 ms and an app boot 240–311 ms. Migrating from nothing took 2.4 seconds.

## What doesn't work instead

- **Emptying the database between tests.** The app caches database rows in memory, so it keeps serving rows that are gone. When tried, 23 of 123 tests failed.
- **Rolling back a transaction around the test.** The app opens its own connections from the pool, so it never sees what the test wrote in its transaction.
- **A container per test class.** Containers starve each other on a busy machine, and tests time out.
- **Unique keys in each test.** Nothing notices the test that forgets.

## A failing test gets fixed

"It already failed before my PR" is not a reason to merge: [`steward.md`, *CI and GitHub traps*](../../.claude/steward.md#ci-and-github-traps). A skip is for a test that needs something special to run, never for one that started failing.
