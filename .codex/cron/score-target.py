#!/usr/bin/env python3
"""Nightly score target: turn reforge surface-score JSON into the worker's brief and the PR section.

  score-target.py brief  START_JSON REFORGE_VERSION       -> section appended to the worker prompt
  score-target.py candidates START_JSON UTC_DATE        -> rotating JSONL queue of score candidates
  score-target.py remaining QUEUE_JSONL OUTCOMES_JSONL   -> progress and next unexamined candidate
  score-target.py report START_JSON END_JSON REFORGE_VERSION -> section appended to the PR body

The wrapper measures; the worker never reports its own score.
"""
import json
import os
import re
import sys
from datetime import date
from itertools import zip_longest

# The rules that price a smell. Every rule not listed here or named as a hotspot in
# debt-ladder.md (rung 14) is structural floor: never a reason for a change.
SMELL_RULES = (
    "internalWiderThanUse", "mutualSectionDependency", "exportedUnusedExternally",
    "actionDispatcher", "crossSectionFullService", "methodParameterOverflow",
    "mutationModeParameter", "writeCapableInterfaceUsedReadOnly", "parameterBagInput",
    "booleanParameter",
)


def setting(name):
    """A named setting; run-daily-debt.sh's CONFIG block holds the defaults."""
    value = float(os.environ[name])
    if not 0 <= value < float("inf"):
        raise ValueError(f"{name} must be a non-negative number")
    return value


def load(path):
    with open(path, encoding="utf-8-sig") as source:
        score = json.load(source)
    if score["build"]["degraded"] is not False:
        raise ValueError(f"{path}: reforge scored a degraded build")
    if not isinstance(score["total"], int) or not isinstance(score["byRule"], dict):
        raise ValueError(f"{path}: not a surface-score report")
    return score


def smell(score):
    return sum(score["byRule"].get(rule, 0) for rule in SMELL_RULES)


def plan(start):
    """Tonight's numbers, all derived from the start score and the named settings."""
    target_percent = setting("SCORE_TARGET_PERCENT")
    ceiling_percent = setting("SCORE_CEILING_PERCENT")
    floor = setting("SCORE_SMELL_FLOOR")
    return {
        "target_percent": target_percent, "ceiling_percent": ceiling_percent, "floor": floor,
        "target": round(start["total"] * target_percent / 100),
        "ceiling": round(start["total"] * ceiling_percent / 100),
        "smell": smell(start),
        # on: a points target. floor: the smell rules are spent, hotspots only. off: no score work.
        "state": "off" if target_percent == 0 else "on" if smell(start) >= floor else "floor",
    }


def compared(start, end):
    """Refuse a hit or miss unless reforge itself compared this end score with this start score."""
    gate = end.get("baseline") or {}
    if start.get("scoringVersion") != end.get("scoringVersion") or start.get("libraryMode") != end.get("libraryMode"):
        raise ValueError("start and end were scored under different scoring versions or modes")
    if not gate.get("verdict") or gate.get("lowConfidence"):
        raise ValueError("reforge returned no confident comparison against the start score")
    for side, score in (("base", start), ("now", end)):
        if (gate["surface"][side], gate["implementationShape"][side]) != (
                score["surfaceTotal"], score["implementationShapeTotal"]):
            raise ValueError(f"reforge's comparison does not match the {side} score")
    return gate


def candidates(start_path, run_date):
    start = load(start_path)
    state = plan(start)["state"]
    if state == "off":
        return

    sections = []
    for group in sorted(start["groups"], key=lambda group: group["name"]):
        entries = []
        for entry in group["topEntries"]:
            rule = entry["rule"]
            complexity = re.search(r"\bCC (\d+)\b", entry["detail"]) if rule == "methodComplexity" else None
            if (state == "on" and rule in SMELL_RULES) or rule == "classSize" or (
                    complexity and int(complexity[1]) >= 20):
                entries.append({"section": group["name"], **entry})
        if entries:
            entries.sort(key=lambda entry: (entry["rule"] not in SMELL_RULES, -entry["points"],
                                            entry["file"], entry["line"], entry["rule"], entry["symbol"]))
            sections.append(entries)

    if not sections:
        return
    offset = date.fromisoformat(run_date).toordinal() % len(sections)
    sections = sections[offset:] + sections[:offset]
    # One candidate per section per pass, even when one section dominates the score.
    ordinal = 0
    for round_entries in zip_longest(*sections):
        for entry in round_entries:
            if entry is not None:
                ordinal += 1
                print(json.dumps({"ordinal": ordinal, **entry}))


def remaining(queue_path, outcomes_path):
    with open(queue_path, encoding="utf-8") as source:
        queue = {entry["ordinal"]: entry for entry in map(json.loads, source)}
    completed = set()
    with open(outcomes_path, encoding="utf-8") as source:
        for outcome in map(json.loads, source):
            ordinal = outcome["ordinal"]
            if ordinal not in queue or ordinal in completed:
                raise ValueError(f"unknown or repeated candidate ordinal: {ordinal}")
            if outcome["status"] not in ("skipped", "rejected", "accepted") or not outcome["evidence"].strip():
                raise ValueError(f"candidate {ordinal} needs a disposition with evidence")
            completed.add(ordinal)
    pending = queue.keys() - completed
    print(json.dumps({"examined": len(completed), "remaining": len(pending),
                      "next": queue[min(pending)] if pending else None}))


def brief(start_path, version):
    start = load(start_path)
    p = plan(start)
    reforge = os.environ["REFORGE_BIN"]
    rules = ", ".join(f"`{rule}` {start['byRule'].get(rule, 0):,}" for rule in SMELL_RULES)
    lines = [
        "## Tonight's score target", "",
        f"Measured by the wrapper on the base commit with reforge {version} "
        f"(scoringVersion {start.get('scoringVersion')}): total **{start['total']:,}** points.", "",
    ]
    if p["state"] == "off":
        print("\n".join(lines + ["Off: `SCORE_TARGET_PERCENT` is 0. Skip rung 14."]))
        return
    if p["state"] == "on":
        lines += [
            f"- Target: **{p['target']:,} points** off the total ({p['target_percent']:g}%). "
            "A target, never a quota: a miss is reported, not repaired with made-up work.",
            f"- Smell rules: {p['smell']:,} points (floor {p['floor']:g}): {rules}.",
        ]
    else:
        lines += [
            f"- **No points target tonight.** The smell rules hold {p['smell']:,} points, below the "
            f"floor of {p['floor']:g}: what is left of them is floor, so they are no longer a source.",
            "- Rung 14 may still take a `classSize` or CC 20+ hotspot under its bar. When none is "
            "workable the rung is drained: carry on down the ladder.",
        ]
    lines += [
        f"- Ceiling: rung 14's own commits move at most **{p['ceiling']:,} points** "
        f"({p['ceiling_percent']:g}%) tonight.",
        f"- Start baseline, scored on the commit this branch started from: `{start_path}`. It lists every "
        "entry (`groups[].topEntries[]`). Never edit it.",
        f"- Score files of your own go in `{os.path.dirname(start_path)}`, one per commit, named "
        "`score-<sha>.json`; never in the checkout.",
        f"- Measure: `{reforge} stop; timeout 30m {reforge} surface-score --solution Humans.slnx --config "
        "reforge.surface-score.json --format Json > score-<sha>.json`, adding `--baseline score-<parent sha>.json` "
        "to compare a finished batch with its parent. Follow rung 14's recovery rules for failed measurements.",
    ]
    print("\n".join(lines))


def report(start_path, end_path, version):
    start, end = load(start_path), load(end_path)
    gate = compared(start, end)
    p = plan(start)
    delta = end["total"] - start["total"]
    lines = [
        "## Surface score", "",
        f"Measured by the wrapper with reforge {version} (scoringVersion {end.get('scoringVersion')}), "
        "base commit → final commit, so growth on `main` is not counted.", "",
        f"- Total: {start['total']:,} → {end['total']:,} ({delta:+,}).",
    ]
    if p["state"] == "on":
        outcome = "**hit**" if -delta >= p["target"] else "**missed** (reported, not a failure)"
        lines.append(f"- Target: −{p['target']:,} ({p['target_percent']:g}%): {outcome}. "
                     f"Ceiling for score-motivated commits: −{p['ceiling']:,} ({p['ceiling_percent']:g}%).")
    elif p["state"] == "floor":
        lines.append(f"- Target: off. Smell rules started at {p['smell']:,}, below the floor of {p['floor']:g}.")
    else:
        lines.append("- Target: off (`SCORE_TARGET_PERCENT` is 0).")
    lines.append(f"- Smell rules: {p['smell']:,} → {smell(end):,} (floor {p['floor']:g}).")
    lines.append(f"- Reforge gate for the whole night: {gate['verdict']} (surface {gate['surface']['delta']:+,}, "
                 f"implementation shape {gate['implementationShape']['delta']:+,}).")
    suspicious = end.get("suspiciousImprovements") or []
    for item in suspicious[:10]:
        lines.append(f"  - **Suspicious improvement**, {item.get('scope')}: {item.get('message')}")
    if len(suspicious) > 10:
        lines.append(f"  - … and {len(suspicious) - 10} more in the runner's end score file.")
    changed = sorted(
        ((rule, start["byRule"].get(rule, 0), end["byRule"].get(rule, 0))
         for rule in set(start["byRule"]) | set(end["byRule"])),
        key=lambda row: (row[2] - row[1], row[0]))
    changed = [row for row in changed if row[1] != row[2]]
    if changed:
        lines += ["", "| Rule | Start | End | Δ |", "|---|---:|---:|---:|"]
        lines += [f"| {rule} | {before:,} | {after:,} | {after - before:+,} |" for rule, before, after in changed]
    else:
        lines += ["", "No rule changed."]
    print("\n".join(lines))


if __name__ == "__main__":
    try:
        {"brief": brief, "candidates": candidates, "remaining": remaining,
         "report": report}[sys.argv[1]](*sys.argv[2:])
    except (OSError, ValueError, KeyError, TypeError, IndexError) as error:
        print(f"score-target: {error}", file=sys.stderr)
        sys.exit(1)
