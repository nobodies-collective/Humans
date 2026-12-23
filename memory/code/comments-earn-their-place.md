---
name: "A comment says what the code can't"
description: "Writing or editing any code comment or XML doc block: a comment says what the code can't (why, a warning, a contract), never what the code does or how it got here."
---

Test: delete it. If a competent reader new to the file isn't misled or slowed, it goes.

**Keep**, in one to three lines: why a choice looks odd, a trap or ordering that matters, an invariant relied on but not checked there, a contract the signature leaves out (null meaning, ordering, side effects).

**Cut:** restating code, history and PR numbers, facts stated elsewhere, what isn't there, boilerplate copied across files, anything stale. Same for `because:` strings. Never edit generated files.

**Why:** short useless comments cost every reader.
