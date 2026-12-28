---
name: "Issue references name their repository"
description: "Bare #N is ambiguous: the retired QA fork's numbers overlap this repo's. Always write `nobodies-collective/Humans#N`, or `peterdrier/Humans#N` for a fork-era item."
---

Everywhere: commits, PR bodies, comments, chat, code, and closing keywords (`Closes nobodies-collective/Humans#N`). If you don't know which repository, ask. A bare `(#N)` in a commit subject from before 2026-12-19 is a fork PR.

`gh` in a checkout targets this repository; pass `--repo peterdrier/Humans` only for a fork-era item.

**Why:** bare numbers have closed the wrong issues.
