<!-- freshness:triggers
  src/Humans.Web/wwwroot/css/tokens.css
  src/Humans.Web/wwwroot/css/site.css
  src/Humans.Base/TagHelpers/**
  src/Humans.Base/Views/Shared/**
  src/Humans.Base/ViewComponents/**
  tools/look-audit/rubric.md
-->
<!-- freshness:flag-on-change
  Tokens, shared components and the look rubric this file names: review the "Use what exists" table and the layout rules when they change.
-->

# Design direction

How a Humans page should look and read. Read it before writing or changing a view. The tokens are in `src/Humans.Web/wwwroot/css/tokens.css`, the components in `src/Humans.Base`, live examples at `/Development/Components`. Where this file and those disagree, the code is right and this file needs a fix.

## The look

A Renaissance workshop ledger: parchment, aged ink, a little gold. Calm, warm, bookish. Serif display type (Cormorant Garamond) for titles, big numbers and field labels, a plain sans (Source Sans 3) for everything else you read or click. Colour is rare, so it means something: gold marks the one main action, sage / amber / rust mark state.

Not this: Bootstrap blue, pink `code`, grey cards, a page of equal boxes, a dashboard of everything.

**Looks come first.** A screen that works and passes every rule can still be ugly, and ugly is a defect. Ask of every new or changed screen, before building it and again on its screenshots: is this ugly, and how could it look better? What ugly means here: [`rubric.md`, *Ugly, here*](../../tools/look-audit/rubric.md#ugly-here). The commonest cause is controls standing open where people only read.

**A good-looking screen outranks a few saved lines, and one pattern per job outranks both.** When the piece that exists would make this screen ugly, the answer is neither the ugly screen nor a better block pasted into the view: improve the shared piece or add one, built once ([Use what exists](#use-what-exists)).

## Who is looking

- **A member on a phone**, once, in a hurry (buying a ticket, signing up for a shift). One job per page. They read top to bottom and stop at the first button.
- **An admin on a laptop**, often (sales, finance, rosters). They scan for the number or the row that is wrong.

Decide which one the page is for before laying it out. A page for both is two pages.

## Every page answers three questions, in this order

1. **Where am I?** One `<page-header>`: title, optional subtitle, status badge beside it, actions on the right.
2. **What matters here?** The one number, state or choice the page exists for, as the most prominent thing under the title. Totals and counts are `_StatTile`s in a `.stats` grid, never a sentence of figures joined by dots.
3. **What do I do next?** One primary button (`btn-primary`) per screen. Everything else is `btn-outline-*` or a link. On a member form the primary button is large and is the last thing on the page.

Then detail, most used first. Reference text, explanations and rarely used actions go last or behind a `<details>`.

## Layout

- **Group by meaning.** A card is one topic with one heading. Keep the count low and rank them: one card is primary, the rest recede. Many blocks of equal weight mean the page needs splitting or ranking.
- **Reading width.** On a member page, forms and prose do not span the page: `col-lg-8`, or `col-lg-6` for a short form. An input is as wide as what goes in it: a name is not a full-width field. Tables and dashboards may use the full width.
- **Admin pages are content-width.** The admin shell sizes a page to its widest block, and every block shares that edge; nothing stretches to fill the screen. The shell caps prose (a table cell and a card footer too), sets a `dl.row`'s values beside its labels, gives a textarea a reading width and sizes each field to what goes in it (a text field defaults to 20rem; `size` sets a longer one). Percent columns (`col-md-4`) take a share of the content's own width and squeeze it, so a row's columns are `col-auto` unless equal columns are the point. What has no width of its own (a chart, an iframe) carries a `width` attribute. A page whose content wants the whole screen (a map, a cross-tab) opts in with `ViewData["BodyClass"] = "page-wide"`.
- **Member forms**: the summary of what you are getting and what it costs sits beside the form on desktop (`col-lg-4`, sticky) and directly above the pay button on a phone. The total is display type (`.display`, or the `.stat .value` scale), not a bold line in a paragraph.
- **Admin pages**: stat tiles, then one `_Table` per question, each with its empty message (`.Empty("...")` on the builder). A hand-written table never shows a header row over nothing. Row actions are a button group or a menu, not a run of text links. A row is for reading: changing its record opens a dialog or the record's page (R101). A table whose rows get worked through one after another (approve, reject, toggle) opts into `.ActInPlace()`: row POSTs then swap in just that table, keeping the reader's place; its actions must redirect back to the page. Add `.Id(...)` where tables render conditionally — without one the table is matched by position.
- **Spacing** comes from Bootstrap's scale (`mb-3` inside a group, `mb-4` between groups). No inline `style=`, except a component's own custom property (`style="--stats-cols: 3"` on a `.stats` grid).
- **No one-off styling, and no one-off fixes for it.** Use the standard utilities the app already uses (`text-muted`, `small`, `mb-3`, `fw-semibold`, grid and flex). Never hand-pick a value in a view: no `display-*` on a non-heading, no `fa-2x`+ or `fs-*` sizing, no hard colours (`text-white`, `bg-dark`, `*-subtle`). A scrolling side panel caps its height with a height step (`mh-280`, `mh-500`), never a hand-set value; a page's main table never scrolls in a box (R5). Don't add a `site.css` class to dress one view either; something several sections need is a shared component, with Peter's approval.
- **Phone first for member pages**: at 390px nothing scrolls sideways, tap targets are at least 40px (the house `.btn` height on phones), and the primary button is reachable without hunting. Admin-shell pages are desktop only.
- **Order by daily traffic across everyone who uses the page.** Voting, Review and Applications serve a handful of Board members: keep them on screen, never as the headline of a dashboard, nav or stat row.

## Use what exists

| Need | Use | Not |
| --- | --- | --- |
| Page title and actions | `<page-header>` | a bare `<h1>`/`<h2>` and a button row |
| The centred title of a landing page (home, about, welcome) | `<page-hero>` with its `<page-hero-title>` (optional `icon`) | `display-*` on a bare `<h1>`, a hand-sized icon |
| A message page (not found, access denied, link expired, thank you): big icon or code, title, short text, one button | `<page-hero>` with `icon` or `code` and `tone` (`danger`, `warning`, `success`, `muted`) | a centred card with an `fa-3x` icon, `display-1` on a code, `text-danger` on a title |
| A state (order, sale, sync) | `<status-badge value="@enum" />` with an `EnumBadgeMap` row from the section | `<span class="badge bg-success">`, raw `@Model.Status` |
| A key number | `<partial name="_StatTile" />` in `<div class="stats">` | a hand-built card, a dot-joined sentence |
| A list of rows | `_Table` via `TableModel.For(...)`, `_Pager`; `.GroupBy(...)` for heading rows, `.Detail(...)` for more to read under a row, `.NoHeader()` for a headerless list; `.Phone(...)` on the columns of a member page's table so it reads as cards on a phone, and `.Css("table-cards-compact")` when people scan the list rather than read each card | a hand-written `<table>` |
| Changing one record of a list, or adding one, on a desktop-only (admin) page | `<record-dialog>`, opened by its address: `.RowHref(g => $"#grant-{g.Id}")` on the table, a link anywhere else (R51); or the record's own page. How the dialog works on a phone is not decided | text fields in the row, a form under it (R101), a hand-built modal |
| When something opens and closes, with an admin's override | `<open-window>` around the page's date fields, over an `OpenWindow`; its state is a `<status-badge>` of `OpenState` | separate open and close buttons, a config flag |
| Nothing to show | `<empty-state>` for a block; `.Empty("...")` for a `_Table` (never `<empty-state>` inside a table) | "None." in a paragraph |
| A person | `<vc:human>` | a name string |
| Money | `amount.ToEuro()`, or `.Currency()` on a table column: the bare figure, no € (R54) | a local `Eur()` helper, `ToString("C")`, "(€)" in a header or label |
| A date or time | `DateFormattingExtensions` | an inline format string |
| An icon | Font Awesome 7 (`fa-solid`): a plain `<i>`, which `IconTagHelper` hides from screen readers; one that alone carries a meaning (a tick in a table cell) has `role="img"` and an `aria-label` | Bootstrap Icons, a hand-written `aria-hidden` in a view |
| A colour, radius, shadow | a `--h-*` token | a hex value |
| A technical value (key, URL, id) | `<code>` styled from tokens | Bootstrap's default pink |

Plain Bootstrap forms, grid and cards need no component. When what exists does not give a good-looking screen:

- **A shared piece that looks wrong is wrong on every page.** Fix it where it lives.
- **A piece this table lacks is built once.** One section uses it: a partial or view component in that section. Several sections share it: it goes in Base, with Peter's yes for the new surface. Ask with a picture of the screen it gives, and keep it in the section until he answers.

Either way it gets a gallery card (`ChromeSlots.WidgetGallery`), updated when the widget changes or goes, and, when shared, a row here. The same hand-built block pasted into a second view is debt.

## Words

Short labels, sentence case, no jargon a first-time buyer would not know. Mark optional fields with "(optional)" after the label, never an asterisk; put `role="alert"` on error alerts and `role="status"` on other alerts; skip filler words ("Please", "Sorry", "Oops", "successfully", "!"). Say a thing once: "VIP ticket, 400 €", not the amount in the label and again in the hint. An error says what to do next. Member-facing strings are localized in every culture; admin pages are exempt, and any admin-gated page belongs on a controller registered in `ISectionAdminNav` (R92).

## Check your work by looking

Reading the markup does not tell you how a page looks. Before calling a new or changed view done, run the `screen-review` skill. It captures the page at 1440px and 390px on local demo data (admin-shell pages at 1440px only); then someone who did not build it looks, twice:

1. **The look.** A score on the look rubric (`tools/look-audit/rubric.md`) and an answer to "is this ugly, and how could it look better?". Ugly means the screen is redrawn from its plan. A list of small fixes does not rescue it, and the author does not overrule the verdict: Peter can.
2. **The rules.** [`screen-rules.md`](screen-rules.md), the yes/no checklist cited by number.

A view is done when it looks fine or better and passes the rules, or the PR says which rule it breaks and why. No build check reads any of this; Peter does, on the PR.
