---
name: "Read an issue's comments and author first"
description: "HARD RULE. Before implementing any GitHub issue/PR, fetch with comments AND author. If `.author.login` isn't `peterdrier` or `swombat`, STOP — get per-issue approval first."
---

- Comments from Peter or Daniel override the body. If they change the scope, say so in the PR. Give workers the comment text verbatim.
- Anyone else's issue: don't branch, code or dispatch. Show Peter the title, body, comments and author, and ask whether to proceed, re-scope or skip. A comment from Peter giving direction is the approval; cite it.

**Why:** the body is the reporter's view and the comments are the decision. Building from the body alone has shipped the wrong feature.
