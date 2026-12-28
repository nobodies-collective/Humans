---
name: "Operator-only pages stay English"
description: "Operator-only pages (`/Admin/*`, `/TeamAdmin/*`, `/Shifts/Dashboard`, `/Monitor/*`) need no new resx keys; public exceptions: `/About/Logos` and the section \"?\" help dialog."
---

The test is who can open the rendered view, not its route: if every role that can is an admin or operator role (a section's managing team counts), add no `Localizer` calls or keys. Existing ones can stay. The access pill is English everywhere.

**Named public exceptions:** `/About/Logos` content, and the section "?" help dialog's guide, glossary and access table (its tab names and buttons stay localized).

Everything else is localized in every culture, including a partial or modal opened from an admin page, and `<img alt>`.
