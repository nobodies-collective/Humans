---
name: design-page
description: "Design or reshape a Humans page (.cshtml) so the first draft follows the house design direction. Use before writing a new view or changing a page's layout. Argument: the page or feature."
argument-hint: "<page or feature>"
---

# Design a page

Decide the page before writing markup. Flat or ugly pages come from skipping steps 1 to 4.

1. **Read** `docs/design/DESIGN.md` in full and "Ugly, here" in `tools/look-audit/rubric.md`. Look at `/Budget` and `/Finance` (4 on that rubric) for hierarchy and calm only: they predate the shared components, so take markup from `/Development/Components`, not from them.
2. **Answer in three lines**, in your reply or the PR body:
   - Who is it for: a member on a phone, or an admin on a laptop?
   - What is the one thing that matters on it (a number, a state, a choice)?
   - What is the one primary action?
3. **Sketch it two or three ways.** Different layouts, not three spacings of one idea: for editing a row, a dialog, the record's own page, and in place are three. Each is a top-to-bottom list of blocks, and a picture wherever the choice is not obvious from the list: a static HTML file on the house CSS (under `src/Humans.Web/wwwroot`: `lib/bootstrap/*/css/bootstrap.min.css`, `lib/google-fonts/*/humans.css`, `css/tokens.css`, `css/site.css`), shot from `tools/look-audit` with `npx playwright screenshot --viewport-size=1440,900 file:///<path>.html <path>.png`. Demo names only.
4. **Ask of each: is this ugly, and how could it look better?** Pick the best-looking one. Less code never decides, and neither does which pieces already exist. Rank its blocks: one is primary, the rest recede. With Peter in the conversation, show him the pictures before building. Without him, the PR says in one line each what was rejected and why.
5. **Build it from one pattern per job.** Use the shared components in the DESIGN.md table where they fit, plain Bootstrap form, grid and card markup otherwise. Where the chosen layout needs a piece that is missing or looks wrong, follow [DESIGN.md, *Use what exists*](../../../docs/design/DESIGN.md#use-what-exists): fix the shared piece, or build the new one once in the section, and ask Peter with the picture before anything goes in Base. Never fall back to the uglier layout because its pieces exist, and never paste the same block into a second view.
6. **Write the view.** Every list has its empty state (`.Empty(...)` on a `_Table`, `<empty-state>` elsewhere). Member-facing strings go in the resx set in every culture. The build's lint names the rest.
7. **Have it looked at**: run the `screen-review` skill. A look verdict of `redesign` sends you back to step 3 with the reviewer's "how could it look better", not to a list of fixes. Then fix what the rule pass finds and re-check by number, three rounds at most.

Report: the three answers, the layouts considered and the one chosen, the screen review block, and anything DESIGN.md did not cover (so it can be added).
