<!-- freshness:triggers
  src/Sections/Humans.Tour/**
  src/Humans.Web/Views/Home/Dashboard.cshtml
  src/Sections/Humans.Onboarding/Views/Welcome/Index.cshtml
  tests/Humans.Tour.Tests/**
  tests/Humans.Integration.Tests/Controllers/TourPageRenderTests.cs
-->
<!-- freshness:flag-on-change
  Anonymous reachability of /Tour, the entry points that lead to it, and the capability claims made in its copy — review when the Tour controller, view, layout or nav contribution changes, when the Welcome link or the dashboard card moves, or when a capability the page advertises is added or removed elsewhere in the app.
-->

# Tour

## Purpose

Public marketing page: what Humans is, in plain language, for visitors evaluating the platform. Styled as a long-form landing page in the nobodies.team visual language rather than in the look of the member pages.

**What good looks like.** Someone from another burn who has never signed in reads one page and knows what Humans does, that it is real and used, and how to reach the team. Every capability the copy names exists in the app today.

**Deliberate choices.** English only; static copy, never live numbers; its own layout, not the member chrome; no data, no services. The headline numbers (humans, sections, languages) are hand-maintained and stay visible: on a public page they carry weight, so they are updated by hand as they change rather than dropped.

**Out of scope.** Per-burn configuration, sign-up or contact forms, live statistics, translations.

## Invariants

- **Tour-1.** Anyone can read the page without signing in.
- **Tour-2.** The page shows no member's data.
- **Tour-3.** The page names only what Humans can do today.
- **Tour-4.** The page always offers a way back into Humans.
- **Tour-5.** The event is called Elsewhere on this page, never "Nowhere": we have no legal right to that name.
- **Tour-6.** The whole page can be read with JavaScript switched off.

## Actors & Roles

| Actor | Capabilities |
|-------|--------------|
| Anyone, signed in or not | Read the page |

## Negative Access Rules

None. The page is public and nothing on it can be changed.

## Concepts

- **Tour page**: the page at `/Tour`. Visitors reach it from the top menu and the Welcome page; members from a card on their dashboard.

## Triggers

None.

## Architecture

**Owning services:** none; one controller and static views
**Owned tables:** none
**Public interfaces:** none

What the code does on purpose, and a change could easily break:

- **Text stays hidden until a script shows it**, but only once that script has run. The script is allowed to run only because `Views/_ViewImports.cshtml` registers Base's tag helpers, which mark it as ours.
- **The copy is hardcoded in English on purpose.** Its readers are outside visitors.

## Reference

- [Authorization](authorization.md): who may call what
