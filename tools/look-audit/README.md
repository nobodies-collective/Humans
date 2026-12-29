# look-audit

Screenshots and measured facts for Humans pages: a few pages of one change (`local.sh`, `shoot.mjs`), or every page of the app (`capture.mjs`).

Install once, from `tools/look-audit`: `npm install`, then `npx playwright install chromium`. Playwright is pinned in `package.json`; nothing global.

## Screens of a change

```bash
tools/look-audit/local.sh [--fresh] [--lang <culture>] <outName> <person> <name=page[::css selector]>... [<person> <name=page>...]
tools/look-audit/publish.sh <pr-number> <outName> <name>-<desktop|mobile>[:<screen>|:crop]...
```

Example: `tools/look-audit/local.sh pr-3070 volunteer home=/ team=Team/Details treasurer budget=/Budget`. The `screen-review` skill (`.claude/skills/screen-review/`) runs these as part of a review.

`local.sh` (Git Bash or Linux; needs Docker, the .NET SDK and Node) builds this checkout, opens its demo (`tests/Humans.DemoData`, the app after two years of use), shoots the pages and stops the demo, also on failure. It stops nothing it did not start. The demo is one that only this script opens (`--name pictures`), and it keeps its data, so the first run in a checkout takes minutes and later ones about half a minute. `--fresh` makes the data again: use it when the change is to data the demo has, a migration or a scene. The demo's log is `out/<outName>.app.log`.

- **A person** is a role from the demo: `volunteer`, `treasurer`, `gate-lead`, `person-042`, or a job: `admin`, `board`, `coordinator`, `finance-admin`, `barrio-lead`. Or `anon`. An unknown one prints them all.
- **A page** is an address (`/Teams`), or an action (`Team/Details`) for the demo's own example of it. `out/<outName>.pages.json` lists every page with who may open it.
- Pages come in English, whatever language the person reads; `--lang es` for another.

Output in `out/<outName>/`:
- `<name>-desktop.png` (1440 wide) and `<name>-mobile.png` (390 wide), the whole page, plus `-fold.png`, the first screen. Admin-shell pages get desktop only.
- A page taller than a screen and a half also gets `-partNN.png`, screen-high pieces (at most 12), and `-small.png`, the whole page shrunk.
- `name=page::css selector` also saves the first element the selector matches as `-crop.png`: the changed part of a page, for the PR.
- `report.json`: the base URL, and per page and width whether the demo answered, the status, landed URL, title, images, facts and serious axe findings.
- `index.md`: each page, its images and its facts. Reviewers and the PR comment start here.

Facts name a rule in `docs/design/screen-rules.md`, the element (a short selector, its text) and the part it sits in. They are measurements, not verdicts:

| Rule | Fact |
|------|------|
| R5 | Admin pages without `page-wide`: a line of text over 720px outside a table cell; a table shut in a box that scrolls |
| R11 | Not exactly one `h1`; a title that does not name the page; a heading level skipped in `main`. Not on a kiosk page (R100) |
| R16 | Phone, member pages: the page scrolls sideways; content cut off at the screen edge |
| R33 | A field with no visible label tied to it (placeholder or `aria-label` alone does not count, unless the `aria-label` repeats its row's words). A label beside the field that names no control is reported as "on screen but not tied". On a kiosk page (R100) an `aria-label` is enough |
| R34 | A radio or checkbox group not in a `fieldset` with a `legend` |
| R45 | An `.alert` with no `role` |
| R57 | A table that sorts by one column only |
| R62 | A nav that links to the page, or marks it with `.active`, but has no `aria-current` |
| R77 | Text contrast below the WCAG ratio (axe), with the colours |
| R80 | Phone, member pages: a standalone control under 40px tall. Links inside running text are exempt; a checkbox counts with its label; a table's only sort button is R57's; a map library's own controls are not measured |
| R82 | An image with no `alt`; a button or link with no accessible name |

Not counted as facts, after checking them on real pages: anything inside a closed `<details>` (it is not in the image; its labels and link names read as empty there), the skip link (hidden until focused), the Development banner's marquee, the brand logo and dropdown toggles in the nav, a rich editor's own hidden input, and wide content that scrolls in its own wrapper.

`npm test` (from `tools/look-audit`) runs `facts.test.mjs`: one small page per fact that once misfired. A fact corrected after a review (R90) gets a case there.

`publish.sh` posts one comment on the PR (marker `<!-- screen-shots -->`, a re-run replaces it) with `gh pr comment --attach` (gh 2.99 or later): at most 6 images, and the facts folded. Name each image to show (`config-desktop:5` is the fifth screen of that capture, `home-mobile` its first, `grants-desktop:crop` its cropped part); it refuses to pick for you, because only what the PR changed belongs there (`screen-review`, *Publish and report*). A capture with no image shown gets one line instead: its name, title and fact count. It refuses a run in which any page did not come from `local.sh`'s own demo or a throwaway one. The demo's host signs its answers (`X-Screen-Action`), has a database of its own and accepts no other; a kept demo that you look around in is refused too, because it can hold what you typed (R91: this repo is public; QA, previews and production show real people).

`shoot.mjs` alone works against a demo that is already open: start it with `--pages <file>` and run `LOOK_AUDIT_DEMO=<file> node shoot.mjs <outName> <person> <name=page>...`. Against a preview, `LOOK_AUDIT_BASE_URL=https://<pr>.n.burn.camp` and `/dev/login/<person>` slugs (`admin`, `volunteer`, `board`, ...): it shows real people, so look, never publish.

## Every page of the app

Captures every page on QA (desktop 1440x900, mobile 390x844 for non-admin pages): screenshots, layout metrics, axe results. Scores are added by reviewers (or agents) from the screenshots, then everything is exported to one spreadsheet.

Run it against a per-PR preview (`https://<pr>.n.burn.camp`): it has its own throwaway database cloned from QA and `/dev/login/admin` works there, so nothing a page view does can touch QA.

Env (never commit or log the login URL):
- `LOOK_AUDIT_LOGIN_URL` GET URL that signs the browser in as an admin (required)
- `LOOK_AUDIT_BASE_URL` default `https://humans.n.burn.camp`

Flow (run from `tools/look-audit`):
1. Routes: `dotnet run routes/Routes.cs -- <abs Humans.Web bin dir> <abs path>/out/routes.json`
2. Capture: `node capture.mjs [--run <id>] [--only <substr>] [--limit N] [--routes file]` writes `out/<runId>/pages.json` and `shots/`. Resumable with `--run <id>`. `routes.sample.json` is a tiny smoke-test input.
3. Score: `look-scorer` subagents (`.claude/agents/look-scorer.md`, Sonnet) score batches of pages against `rubric.md` in two independent passes (`scores-a/`, `scores-b/`); `node merge-scores.mjs <runId>` takes the median into `scores/` and lists pages whose passes disagree by more than 1 point, which get a third pass.
4. Export: `node build-xlsx.mjs [runId]` writes `out/<runId>/look-audit.xlsx`.

Only routes marked `safe` in `route-review.json` are visited. That file comes from reading every GET action for writes, audit entries, peeks, sends, syncs and downloads; when `routes.json` gains or changes a route, review it first (it stays unvisited until then). `SKIP_RE` in `capture.mjs` is a second net; templates with params are filled from links found on visited pages, else marked `no-sample`.

`out/` from a preview or QA holds screenshots with real member data: never commit, attach or publish it.
