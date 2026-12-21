---
name: "Open authorized PRs without asking"
description: "Open authorized PRs without asking. Follow the attribution template and request `@codex review` once at ready. Check the release and nightly runner exceptions."
---

Finished, authorized work: push the branch and open the PR against `main` from the [template](../../.github/pull_request_template.md), with its attribution option. More pushes coming: open it as a draft. Post one `@codex review` comment when it is ready, never again.

Work that belongs together is one PR, phased plans included. Specs ride the implementation's branch. Parallel lanes each branch from `origin/main`, never from each other. Fix an easy related gap in the PR at hand; an unrelated one needs Peter's yes.

**Exceptions:** releases go through `/release`; the nightly debt agent only commits ([wrapper](../../.codex/README.md)).
