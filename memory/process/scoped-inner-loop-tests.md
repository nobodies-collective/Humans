---
name: "Test what the change can break"
description: "Scope tests by consumer: prose needs no build, one section its own tests, script edits the browser module tests; cross-section or unclear needs `Humans.Web.Tests` and full gate."
---

- **Prose:** link and claim checks. Content the app or a tool reads (guides, help, prompts) gets its consumer's tests.
- **One section:** `dotnet test tests/Humans.<Section>.Tests -v quiet`.
- **`wwwroot/js`:** `node --test 'tests/Humans.*.Tests/Browser/*.test.*'`; `dotnet test` never runs these.
- **Scripts and hooks:** isolated fixtures; a green build proves nothing.
- **Contracts, Base, Shell, several sections, or unsure:** `tests/Humans.Web.Tests` and the full `dotnet test Humans.slnx -v quiet`.

**Why:** the full suite is slow, and CI runs it anyway.
