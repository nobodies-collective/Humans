---
name: screen-review
description: "Review Humans screens by looking at them: capture phone and desktop on local demo data, a fresh verdict on the look (is it ugly, how could it look better), a pass against the screen rules, numbered findings, re-check by number. Use before opening or updating a PR that changes how a page looks or flows, and when asked to review a screen or a UI PR. Argument: the pages, or a PR number."
argument-hint: "<page...> | <pr number>"
---

# Screen review

A screen is done when someone who did not build it has looked at it: first at how it looks, then against the rules.
Reading the code does not count.

- The look: `tools/look-audit/rubric.md`, the 1 to 5 scale and what ugly means here.
- Rules: `docs/design/screen-rules.md` (numbered, each tagged with who checks it). Cite them by number.
- Direction: `docs/design/DESIGN.md`.
- Capture: `tools/look-audit/local.sh`; its README says what it writes and measures.
- Briefs for the two reviewers: `reviewer-brief.md`, beside this file.

No visible change (a rename, a refactor that renders the same markup)? Skip the review and write
`Screen review: not needed: <reason>` in the PR body.

## 1. Scope

List the pages the change touches. Given a PR number: its changed `.cshtml` files
(`gh pr view <n> --json files`), then the route of each through its controller action. For each page name the
persona that sees it (`volunteer`, `coordinator`, `treasurer`, `admin`, ... or `anon`; one per way the page differs),
the state that matters, and what changed on it in a few plain words. The demo (`tests/Humans.DemoData`) is the only
data; a state it does not reach gets a scene there, or is said, not faked.

Phone (390px) and desktop (1440px). Admin-shell pages (`/Admin/*`, `/TeamAdmin/*`, ...) are desktop only; the
capture knows which. There is no dark theme.

## 2. Capture

Once per machine, in `tools/look-audit`: `npm install`, then `npx playwright install chromium`. Then, from the repo
root:

```bash
tools/look-audit/local.sh <outName> <persona> <name=page[::css selector]>... [<persona> <name=page>...]
```

`outName` is `pr-<n>` or the branch name, with `-r2`, `-r3` on later rounds. Names are unique across personas
(`teams-vol=/Teams`). A page about one record goes by its action: `team=Team/Details`. Where the change is one part of
a page, add `::` and a selector for that part (`"program=/Preapprovals/Admin/3::#grants"`): the part is also saved
alone, as `-crop.png`. The first run in a checkout takes minutes, later ones about half a minute; put `--fresh` first
when the change is to what the demo's data holds. Output:
`tools/look-audit/out/<outName>/`, starting at `index.md`.

Open `index.md` first. A page that landed somewhere else, or did not return 200, is not the page: fix the scope or
the persona and capture again.

## 3. The look

Start a fresh agent with `reviewer-brief.md` part 1. It gets the images, the look rubric and what changed on each
screen, and nothing else: no rules, no code, no diff, no `index.md`. Save its reply as `out/<outName>/look.md`.

It ends with a verdict per screen: `redesign`, `fine` or `good`.

**`redesign` stops the review of that screen.** No rule pass, no list of fixes: nudging an ugly screen makes a
bigger ugly screen. Go back to the plan (`design-page` step 3) with the reviewer's "how could it look better", lay
the screen out another way, capture again, and give the new images to a new fresh reviewer who has not seen the
earlier round. You do not overrule the verdict, and you do not ask the same reviewer again. Still `redesign` after
two redraws: stop, open the PR as a draft, and ask Peter with the pictures
([questions-for-peter](../../../memory/process/questions-for-peter.md)).

`fine` and `good` go on to the rule pass. Take the "how could it look better" notes that are cheap; say which you
left.

## 4. Rule pass

Start a second fresh agent with `reviewer-brief.md` part 2: the rules, DESIGN.md, `index.md`, the images, the look
notes and the changed markup. Save its reply as `out/<outName>/findings.md`. Every finding cites a rule number, a
measured fact or a named image.

Both are fresh because you have read the code and see what you meant, not what is there. Spawn each with
`subagent_type: "general-purpose"` and `model: "sonnet"`; the repo blocks a spawn without an explicit model. The
look finishes before the rule pass starts. One reviewer takes about ten pages.

A single page may use one reviewer for both passes: part 1 first, then part 2 sent to the same agent
(`SendMessage`) once its look notes are in and the verdict is not `redesign`.

## 5. Triage

Findings are hypotheses. Check each against its image yourself, and the markup where it cites markup. A measured
fact is a measurement, not a verdict: open the part it names and confirm it. Decline what is wrong, outside the
change, or a capture artefact (a sticky bar drawn mid-page in a full-page image, a sidebar that stops at the
first screen), and write down why.

A fix must not cost the look: a rule fix that makes the screen bigger, busier or heavier is the wrong fix. Break the
rule, say so, and propose the edit (step 9).

Older screens break R53, R59 and R76 everywhere. Those are in scope only on the part the change reshapes (see
"Screens that predate the rules" in the rules file).

## 6. Fix the class, not the instance

A clipped label on one card is usually every card; a missing `role` on one alert is usually the partial. Fix where
the class lives (the shared partial, the tag helper, the section's layout) and say so.

## 7. Re-check by number

Capture again (`<outName>-r2`). A fresh rule reviewer gets the earlier `findings.md` and marks each number `fixed`,
`partly` or `still`, with the image that shows it; new findings take new numbers. Numbers never change. Where the
fixes changed the layout, the look is judged again too, by a new fresh reviewer. Stop at no `blocker` and no open
`fix`, or after three rounds, and say what is open.

## 8. Publish and report

**At most six images on a PR, each showing something the PR changed.** However they get there:

- One image per changed screen or state. A change to part of a page is shown as that part (`:crop`, or the one
  screen it sits on), not as the whole page.
- A before beside the after only where the change cannot be seen without it. A changed word or label gets a line of
  text, not a picture.
- No second copy of a screen for another role or another width unless that role or width is what changed.
- Nothing visible changed (an upgrade, a refactor): no images.
- More than six changed screens: the six that show the most; name the rest in a line.
- All of them in one comment that starts `<!-- screen-shots -->`. Not in the PR body, not in a second comment.
- Never from QA, a preview or production: they show real people (R91).

```bash
tools/look-audit/publish.sh <pr-number> <outName> <name>-<desktop|mobile>[:<screen>|:crop]...
```

posts that comment from a `local.sh` run; a re-run replaces it. Name each image (`grants-desktop:crop`,
`config-desktop:5` for a block on the fifth screen); it posts nothing unpicked and refuses more than six or any run
that is not local demo data. Captures left out get a line of text. A state it cannot reach (an open dialog) may be
shot by hand on the same local run and attached to that one comment, under the same limits.

Then put this block in the PR body. No check reads it; Peter reads it.

```
## Screen review
Captured: <page> as <persona>, ... (phone and desktop, local demo data). Images: the "Screens" comment.
Look: <page> <n>/5 <verdict>, ...; redrawn <n> times; taken from "how could it look better": <what, or none>.
Measured facts: <n, or none>; <n> confirmed in the images.
Rule pass: <n> findings (<n> blocker, <n> fix, <n> nit).
After round <n>: fixed <numbers>; declined <number: reason>; open <number: why>.
Rules: not covered <one line each, or none>; misfired <one line each, or none>.
```

## 9. Feed the rules (R90)

Each "not covered" and "misfired" line becomes a proposed edit to `docs/design/screen-rules.md` in the same PR, or
an issue. A new rule takes the next free number; numbers are never reused or moved, and a rule's wording changes
only through such an edit. A look verdict Peter overturns, either way, becomes an edit to "Ugly, here" in the
rubric.

## What goes wrong

- Reviewing from the code. Open the images.
- Answering `redesign` with fixes. Redraw it.
- Citing a rule that only half fits. Write `no rule`; that is how the rules grow.
- Taking a measured fact on trust. Confirm it in the image, or decline it as an artefact.
- Closing the one case and leaving the class.
- Screenshots from anywhere but a local demo run.
- Whole pages where a part changed, a picture per role, or the same images posted twice.
