---
name: "Razor errors in files you never touched"
description: "Build reports Razor/CS errors (RZ1021, CS1010, CS0103) in `.cshtml` your branch never touched: restart the build server, never edit the views. One build at a time."
---

Confirm with `git diff origin/main --stat -- <path>`, then `dotnet build-server shutdown` and rebuild. `dotnet build`, `dotnet test` and `reforge` share one compiler server; two at once corrupt it.

**Cloud container:** rebuild with `MSBUILDDISABLENODEREUSE=1` and `-m:1`; still broken, install a clean SDK in the scratchpad and point `DOTNET_ROOT` and `PATH` at it. Never run `dotnet clean` or delete `bin/`/`obj/` there: it removes prebuilt binaries nothing can restore.

**Why:** the views are valid; the compiler state is corrupt.
