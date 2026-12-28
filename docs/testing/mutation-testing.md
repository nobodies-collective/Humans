# Mutation Testing

This repository uses Stryker.NET for mutation-test probes.

The test projects use xUnit v3, so Stryker should run through the Microsoft
Testing Platform runner rather than the default VSTest runner.

## Required settings — `concurrency: 16`, `coverage-analysis: off`

Every Stryker config in this repo must set `concurrency: 16` and
`coverage-analysis: off`. There are **two independent failure modes**, both
demonstrated empirically on 2026-05-23 against a `TeamService` probe (700
testable mutants). Do not conflate them.

**1. Concurrency 16, never higher.** This machine has ~16 effective cores. At
`concurrency: 24` the test host is starved and trips Stryker's timeout watchdog
on mutants that cannot possibly hang — e.g. *string-literal* mutations, which
never alter control flow. Stryker counts a Timeout as a kill, so these false
timeouts silently inflate the score:

| threads | coverage | Killed | Survived | Timeout | Score |
| ------: | -------- | -----: | -------: | ------: | ----: |
| **24**  | off      | 391    | 88       | **221** | **87.43%** |
| 16      | off      | 327    | 369      | 4       | 47.29% |

At 24 threads, ~40% of the "kills" (281 of 700) were false. The honest score is
~47%. **Any mutation score in this repo recorded at concurrency 24 — including
older entries in `docs/architecture/maintenance-log.md` — is inflated and should
be distrusted.**

**2. `coverage-analysis: off`, never `perTest`/`all`.** `perTest` coverage
capture is **nondeterministic** in this xUnit-v3/MTP environment. Two `perTest`
runs over *identical* code (same tests, `concurrency: 16`) produced wildly
different results, while `off` over the same input was stable:

| coverage | run | Killed | Score |
| -------- | --- | -----: | ----: |
| perTest  | A   | 356    | 51.00% |
| perTest  | B   | **105**| **15.14%** |
| off      | A   | 358    | 51.14% |
| off      | B   | 358    | 51.29% |

`perTest` swung **250 mutants between identical runs**; `off` was deterministic
to ±1 (a timeout flip). A before/after gate cannot tolerate that — a bad
`perTest` run fakes a massive `Killed→Survived` regression. `off` runs every
test against every mutant (no coverage map to corrupt), so it is slower but
reliable; that is the correct trade for a gate. The cost: no per-test
attribution and no `NoCoverage` bucket (untested mutants report as `Survived`).

(A small number of `perTest` runs happen to agree with `off` — which is exactly
how this setting slipped in briefly. Don't trust a lucky pair of runs; sample it
and it breaks.)

## Chunking a large file

A 2,000-line service runs past the 10-minute foreground cap, so split it:

1. The mutate span `{a..b}` counts **characters, not lines**. A wrong span reports `0 total mutants`.
2. `wc -c` the file, split it into spans overlapping by about 1,000 bytes, one config and one `-O <outdir>` per span.
3. Merge the `mutation-report.json` files by mutant id, skipping `Ignored`/`CompileError`. Score = killed / (killed + survived).
4. Ids are stable only across runs of identical source. After an edit, compare on `(mutatorName, replacement, stripped source line)`.

## Setup

```powershell
dotnet tool restore
```

## Runs

A config sits in the test project it runs, and `project` names the section it mutates:

| Test project | Config | Mutates |
| --- | --- | --- |
| `Humans.Base.Tests` | `stryker-smoke-config.json` | `SlugHelper` only |
| `Humans.Base.Tests` | `stryker-config.json` | all of Base |
| `Humans.Finance.Tests` | `stryker-config.json` | all of Finance except its migrations |
| `Humans.Shifts.Tests` | `stryker-shifts-config.json` | the services |
| `Humans.Users.Tests` | `stryker-profiles-config.json` | the profile services and the email authorization |
| `Humans.Users.Tests` | `stryker-profiles-contracts-config.json` | `ProfileCompletion` in Users' contracts |

Run the smoke config first, to check that Stryker is wired correctly:

```powershell
Push-Location tests/Humans.Base.Tests
dotnet tool run dotnet-stryker --config-file stryker-smoke-config.json
Pop-Location
```

For another section, copy the nearest config into its test project and change `project` and `mutate`.

Stryker's MTP runner currently does not reliably honor `test-case-filter` in
this repo. Prefer a narrow `mutate` glob plus a clean full initial test run.

## Test Utility Review

For method-level behavior ownership and recorded review decisions, see
[`test-utility-review.md`](test-utility-review.md). The script below remains a
file-level heuristic for choosing what to inspect.

Use the manual utility analysis script to find test files that are more likely
to be maintenance debt than useful signal:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/analyze-test-utility.ps1 `
  -Top 50 `
  -StrykerReport local/stryker-runs/<run>/reports/mutation-report.json
```

The script writes JSON, CSV, and Markdown under `local/test-utility/`. The
Markdown report has two queues:

- `Top Review Candidates` includes every kind of test, including architecture
  tests and manual ratchet helpers.
- `High-Confidence Test-Debt Candidates` excludes architecture ratchets and is
  the better starting point for deletion, consolidation, or replacing
  implementation-shape tests with behavior tests.

The score is intentionally heuristic. Treat it as a triage queue, then inspect
the candidate file before removing anything.

## Manual Test-Count Gate

Until this is wired into CI, use `Test attributes` from the utility report as
the manual test-count ratchet: compare the branch with `main`. For normal PRs,
the expected rule is no net increase in test attributes unless
the PR explains why the new test surface is worth the added maintenance cost.
Prefer one of these outcomes:

- Delete duplicate or low-value test methods outright.
- Add behavior coverage while deleting or consolidating lower-value shape tests.
- Keep a small number of intentional safety-net tests, such as DI cycle
  resolution checks, even when they look mock-heavy or reflection-heavy.

Use Stryker results as a quality signal, not as a deletion counter. Surviving
mutants usually mean production behavior is undertested; they do not prove that
existing tests are redundant. Good deletion candidates are files that combine a
high utility debt score, weak behavioral assertions, and no clear mutation or
policy value after manual inspection.
