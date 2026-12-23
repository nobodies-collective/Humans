---
name: "Build and test quietly, without truncating"
description: "Always pass `-v quiet -clp:ErrorsOnly` to `dotnet build` / `dotnet test`. Never pipe their output through `tail`/`head`/`grep` — truncation hides failure details."
---

If the output is still long, redirect it to a file and read the file.

**Why:** the failing test's name and message sit above the summary, so truncating forces a full re-run. `-clp:ErrorsOnly` hides the wall of obsolete-usage warnings until nobodies-collective/Humans#691 closes; errors and test results still print.
