---
name: admin-pages-content-width
description: "Writing or reshaping an admin-shell view: the page is as wide as its content, never the screen. Full width is opt-in per page with `page-wide`."
---

An admin-shell page is sized to its widest block (`.admin-page`, `width: fit-content` in `admin-shell.css`). No table, card, alert or field stretches to fill the screen. A page opts into the full width only when its content wants it (a map, a cross-tab, a preview): `ViewData["BodyClass"] = "page-wide"`.

**Why:** Peter, 2026-12-20: "all admin screens are no longer to have this full width thing by default. It's OPT IN only. otherwise, stuff takes up as much width as it takes." A two-column table stretched across 1800px is unreadable.

**How to apply:** In an admin view, columns that hold content are `col-auto`; a percent column (`col-md-4`) takes a share of the content's own width and squeezes it. A long text field carries `size`; a chart or iframe carries `width`. No `w-100` to fill the page. Member pages keep their capped container and `col-lg-8` reading width. Detail: `docs/design/DESIGN.md` (Layout) and screen rule R5.

**Related:** [[design-direction-for-views]], [[no-one-off-styling-in-views]]
