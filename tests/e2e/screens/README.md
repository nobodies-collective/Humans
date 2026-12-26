# Browser checks on demo data

Every page of the app on [`tests/Humans.DemoData`](../../Humans.DemoData/README.md), opened by somebody who may see it, in
every language, plus the answers behind the pages: lookups, exports, files, and what a person must not get. They run on this
machine only; the suite in `../tests` runs against QA.

```bash
cd tests/e2e
npm ci && npx playwright install chromium       # once
npx playwright test --config screens.config.ts
```

The run starts a demo of its own, tells its story, and throws it away at the end. That takes minutes. To run
the checks more than once, keep one open and name its file:

```bash
dotnet run --project tests/Humans.DemoData -- --throwaway --pages /tmp/demo/pages.json
HUMANS_SCREEN_MANIFEST=/tmp/demo/pages.json npx playwright test --config screens.config.ts --project=screens routes.spec.ts
```

`free-camping.spec.ts` needs a new demo each time; the others can run again on the same one. The checks change people's
language, camping plans, barrio members and settings, so they refuse a demo that keeps its data. Keep the one worker and no
retries.

- **What is opened** comes from the demo's list of pages. A new page about one record needs an example in
  `tests/Humans.DemoData/Pages/PageExamples.cs`; the last check in `routes.spec.ts` fails until it has one. The words the
  example shows are what the check looks for, unless `signals` names something better.
- **Who answered** is in the headers `X-Screen-Action`, `X-Screen-Result`, `X-Screen-Actor` and `X-Screen-Culture`, which
  only the demo's host sends. They tell a page from a sign-in, a refusal or an error page.
- **What it doesn't say:** whether a translation is any good. For missing ones, run the localization sweep
  (`HUMANS_INTEGRATION_TESTS=1 RUN_LOCALIZATION_SWEEP=1 dotnet test tests/Humans.Integration.Tests --filter FullyQualifiedName~LocalizationCoverageSweep`),
  which writes `localization-sweep-report.md` at the root and passes whatever it finds.

`SCREEN_ENGLISH_ONLY=1` opens the pages in English only.
