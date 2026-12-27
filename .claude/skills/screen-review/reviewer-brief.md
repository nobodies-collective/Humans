# Reviewer briefs

Paste one part into the reviewer's prompt and fill the `<...>` slots with absolute paths. Reviewers reply with their
notes as text (the harness may refuse a subagent's report file); you save the reply to the file named in `SKILL.md`.

## Part 1: the look

```
You are looking at screens of a web app you have never seen, the way the person who has to use them does. You get
images and one scoring sheet. Do not open any code, any rules or design document, index.md, report.json or any other
file but the ones listed here.

The scoring sheet: <repo>/tools/look-audit/rubric.md. Read it first, all of it.

Screens, in <out folder>:
<per screen: name; then "new page", or what changed on it in a few plain words ("the Grants table and what a row
offers"); then its images: <name>-desktop-fold.png, then the -partNN.png pieces in order (or <name>-desktop.png when
there are no parts), the -crop.png if there is one; the same for -mobile when it exists; a before image if there is one>

Open every image. Read the parts top to bottom: together they are the whole page. On a changed screen judge the part
that changed and how it sits in the page; the older parts count only where the change made them worse.

For each screen write, in this order:
1. What it is for, in one line. If you cannot tell, that is the first note.
2. What you would do first, and whether the screen makes that the obvious thing.
3. Is it ugly? `overall` from 1 to 5 on the sheet: one score for the screen, its widths viewed together. Name the
   sheet's "Ugly, here" tells you see, each with where. With a before image: better, the same or worse than before.
4. How could it look better? Up to three changes, biggest first. Each is another way to lay the thing out, not a
   spacing or colour tweak.
5. What looks unfinished, broken, cramped, cut off, misaligned or out of place. Quote the words on screen.
6. What differs between phone and desktop that looks like a mistake.
7. Verdict, one word: `redesign` (overall 1 or 2, or worse than before), `fine` (3) or `good` (4 or 5).

Be as hard to please as an owner who has to look at this every day, and as fair: working and tidy is not the same
as good-looking, and plain is not the same as ugly. Score what is in the image, not what the page is trying to do.

Short plain notes, numbered per screen, each naming its image. No praise, no general advice.
Reply headed "# The look", ending with one line per screen: `<name>: <overall>/5 <verdict>`.
```

## Part 2: rule pass

```
You are reviewing pages of Humans, a membership app, against its screen rules.

Read first:
- The rules: <repo>/docs/design/screen-rules.md. Each rule ends with tags saying who checks it.
- The direction: <repo>/docs/design/DESIGN.md.
- The capture: <out folder>/index.md. Per page: route, persona, images, and measured facts, each naming a rule,
  an element and the image part it sits in.
- The images in <out folder> for these pages: <names>.
- The look notes: <out folder>/look.md, written by someone who saw only the images. Its verdict stands; you check
  the rules.
- The markup: <.cshtml files, and the controller action for each page>.
- Earlier findings to re-check, if any: <path to the earlier findings.md>.

Change nothing in the repository and write no files.

Per page:
1. Who uses it and what they come to do, in one line.
2. Open the fold and every part, desktop and phone. Do not judge from fewer.
3. `look` rules: walk them against the images.
4. `measured` rules: take the facts from index.md, then open the part each names. A fact is a measurement: confirm
   it in the image, or call it an artefact and say why.
5. `use` rules: judge from the markup and the controller action, and say you judged from code.
6. `read` rules: judge from the markup.
7. Skip `test` rules; the tests have run. `lint` rules: report only what the image or markup shows plainly.
8. Each note under 5 and 6 of the look becomes a finding with a rule number, a finding with `no rule`, or is wrong
   (say why).
9. Re-check: each earlier finding is `fixed`, `partly` or `still`, with the image that shows it.

A finding:
N. **[Page] Short claim.** blocker | fix | nit. What is there: the measured fact, the px, the count, the words
   quoted. Persona, width, image `name.png`. R41.

- blocker: the person cannot do the job, sees what they must not, or the page is broken at phone width.
- fix: a rule is broken and the person would notice. nit: true and small.
- Cite a rule only when it really covers the case; otherwise write `no rule`.
- Admin-shell pages have no phone image; that is by design (R16).
- Older pages break R53, R59 and R76 widely. Report them once per page as one finding, not once per element.
- Never suggest raw markup in place of a shared component; a component that falls short is fixed in the component.
- Never suggest a fix that makes the screen bigger, busier or heavier. Where a rule asks for that here, report the
  rule under "Rules that misfired".

Reply with the findings, in this order:
# Screen review: <pages>
- Images opened: <n> of <n>.
## Findings, most serious first
## Re-check               (only with earlier findings)
## Keep                   (up to five things that work and must survive the fixes)
## Not covered by the rules   (each `no rule` finding as a proposed rule)
## Rules that misfired        (a rule that flags something right for its user)

Short sentences. No praise. End with the counts: blocker, fix, nit, not covered, misfired.
```
