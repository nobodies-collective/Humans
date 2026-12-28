---
name: "Check what's left to fix before proposing"
description: "Before proposing a fix: check what the code already handles, state the leftover risk in one line, ask if it's too complicated. No mechanisms for rare cases."
---

Lead with "already handled by X; what's left is Y". Someone hurting only themselves through deliberate odd use is not ours to engineer away. If the fix needs a new interface member, a new mechanism, or a caveat for its caveat, it is probably wrong: say so. Ask Peter a yes or no on whether the risk matters, not a menu of mechanisms.

**Why:** elaborate designs keep turning out to guard a gap the code had already closed.
