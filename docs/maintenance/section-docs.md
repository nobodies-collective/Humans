# Section docs trim

Weekly unattended pass that keeps the section docs short. The [maintenance dispatcher](dispatcher.md) starts it on Sundays; anyone can run it by hand: "follow docs/maintenance/section-docs.md". Read CLAUDE.md and AGENTS.md first and follow them. Never merge, never force-push, never stall on a prompt ([`dispatcher.md`, *Unattended runs never prompt*](dispatcher.md#unattended-runs-never-prompt)).

## Rules

- **The git log is the history, and nothing else is.** The docs say only what is true now.
- **The bar is [`SECTION-TEMPLATE.md`](../sections/SECTION-TEMPLATE.md).** Don't restate it or invent a stricter one.
- **This run cuts and corrects.** It adds nothing except the words a correction needs. No doc ends longer than it started.
- **Never touch `## Purpose`.** Peter approves its wording. List a problem there under **Needs Peter**.
- **A real rule is never lost.** Shorten it or move it to the file that owns it. Delete it only when it is repeated, already said by the code, or false. IDs are permanent: never renumber or reuse one.
- **The freshness sweep owns drift.** Don't check unchanged docs against the code here.

## Steps

1. **Backpressure check.** If a PR whose branch starts `section-docs/` is open, report its link in one line and stop.
2. **Find what changed.** The base is the newest commit from `git log origin/main --grep='^docs: section docs trim' --format=%H -n 1`; with none, `bd5bdc1c4`. Take `git diff --numstat <base> origin/main -- 'src/Sections/*/Docs/*.md'`, keeping only each section's `<Section>.md`, `data-model.md` and `routing.md`. Nothing changed: say so in one line and stop.
3. **Read each changed doc whole**, the one that grew most first, and the diff that changed it. Remove or shorten:
   - history: what changed, why, what was there before, PR numbers, dates;
   - anything the code or a generated file already says;
   - repeats, within the doc or of a repo-wide rule;
   - invariants that are not one plain sentence, and plumbing presented as a rule;
   - field tables, route lists and dependency lists in the main doc.
4. **Check before you reword.** Verify every sentence whose meaning you touch against the code. If the doc and the code disagree and the doc states a rule, the code may be the bug: leave the sentence and list it under **Needs Peter**.
5. **Find the source.** For each doc that grew, name the PR that grew it. If the same job keeps adding text (the freshness sweep, section doctor), fix the instruction in its doc in the same PR.
6. **Verify.** No new broken links or anchors, including links into the docs you changed, and `docs/scripts/freshness-checks/docs-readme-index.sh` and `verify-triggers.sh` pass. The Agent reads these docs, so run `dotnet test tests/Humans.Agent.Tests -v quiet`.
7. **Open one PR** from `section-docs/YYYY-MM-DD` to `origin/main`, titled `docs: section docs trim YYYY-MM-DD`: a table of doc, words at the base, words before this run, words after, and the PR that grew it; then **Needs Peter**, numbered one-line decisions, if any. With any, add the `question` label ([`questions-for-peter`](../../memory/process/questions-for-peter.md)). If nothing needs cutting, open no PR and say so in one line.
8. **Update your row** in `docs/architecture/maintenance-log.md` in that PR.
9. **Tend it** until CI is green, under the normal steward rules. Report in at most 5 lines.
