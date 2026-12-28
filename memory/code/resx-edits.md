---
name: "Edit resx files by exact replacement, one culture at a time"
description: "Adding, removing or rewording a `.resx` entry: exact-string replacement, once per culture file. Never `sed`, never an XML round-trip."
---

- Change a `<value>` by replacing its exact text once. Add or remove a whole `<data>` block, anchored on a single-line entry present in every culture.
- One edit per culture file, never a pass over a glob. Then check that every culture carries the same keys.
- Prefix a new key with its section's name (`Users_`, `Tickets_`); don't rename old ones in passing. Exempt: `SharedResource`, `Issue_` in Issues, and `Enum_{TypeName}_{Value}`, which is looked up by type name.

**Why:** values wrap across lines, and a round-trip rewrites the header and spacing.
