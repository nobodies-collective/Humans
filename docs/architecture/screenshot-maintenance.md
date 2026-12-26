# Screenshot Maintenance

Process for keeping screenshots in `docs/guide/` current. A guide page
without a picture has no placeholder for one: members would read it.

## Capture environment

- The dev server runs on `nuc.home`. Start it locally with `dotnet run --project src/Humans.Web` if needed.
- Seed data via the dev seed login gives you a reliable fixture set for common screenshots.
- Use a consistent browser (Chrome/Edge at 1440×900 is the default) so screenshots feel uniform.
- Capture at 2× for retina clarity, but save as PNG at standard resolution.

## Naming convention

- Store images at `docs/guide/img/<section>-<slug>.png`.
  - `<section>` is the lowercased section filename (e.g., `user_profiles`, `teams`, `legalandconsent`).
  - `<slug>` is a short kebab-case description of what's in the shot (e.g., `edit`, `contact-field-visibility`).
- Examples:
  - `docs/guide/img/profiles-edit.png`
  - `docs/guide/img/shifts-signup-page.png`
  - `docs/guide/img/admin-audit-log.png`

## Adding a picture

1. Capture the screenshot and save it at the naming convention above.
2. Add it to the page: `![Profile edit page showing contact-field visibility controls](img/profiles-edit.png)`
3. The alt text doubles as a caption — keep it descriptive.

## Cadence

Screenshot review is part of monthly maintenance. Each month:

1. Open the app at `nuc.home` and spot-check existing screenshots against the live UI.
2. Replace outdated images (UI has changed) and add any that have become important.
3. Log the review in `docs/architecture/maintenance-log.md`.

Don't chase perfection — a low-traffic guide is fine without pictures. Priorities:

1. `GettingStarted.md` and `Profiles.md` (every user sees these).
2. Sections with complex UI flows (Shifts, Budget, Camps).
3. Everything else.
