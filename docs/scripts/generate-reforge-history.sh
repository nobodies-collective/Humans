#!/bin/bash
# Regenerate docs/reforge-history.csv — one row per DAY on main (the day's last
# commit that loads; a day with none is skipped), with semantic codebase metrics from the reforge
# snapshot tool.
#
# Usage: bash docs/scripts/generate-reforge-history.sh [--full]
#
# Modes:
#   default: incremental — append rows for days strictly after the last date
#            already in the CSV.
#   --full:  rebuild from scratch, replacing the CSV only after snapshots succeed.
#
# Requirements:
#   - reforge CLI on PATH (install via `dotnet tool install -g Reforge`)
#   - dotnet SDK on PATH (each day's checkout is restored before its snapshot)
#   - bash 4+
#   - working tree may be dirty — historical per-day snapshots are computed
#     in a throwaway `git worktree add --detach` checkout, so the caller's
#     tree is never stashed, checked out, or otherwise touched (see
#     nobodies-collective/Humans#971: this used to stash the caller's tree
#     and leave it checked out at whatever commit the loop last visited on
#     interrupt — silently reverting concurrent edits from other processes
#     sharing this worktree, e.g. /freshness-sweep's drift-fix subagents).
#
# Implementation notes:
#   - Historical per-day snapshots are computed in a throwaway
#     `git worktree add --detach` checkout (SNAPSHOT_WORKTREE below). Every
#     `git checkout <commit>` and `reforge snapshot` in the loop is scoped to
#     that throwaway worktree, so the caller's HEAD and tracked files are
#     never touched — including on interrupt, since there's nothing to
#     restore in the caller's tree in the first place.
#   - Snapshots are written to per-iteration temp files OUTSIDE the worktree,
#     then concatenated into the CSV at the end. This avoids dirtying the
#     tracked CSV during the loop (which would block subsequent `git checkout`
#     inside the throwaway worktree).
#   - We avoid setting any shell variable named `TMP` / `TEMP` / `TMPDIR`,
#     because on Windows those names overlap with the env vars MSBuild uses
#     for its temp directory; clobbering them makes Roslyn's project loader
#     crash with "Cannot create '<path>' because a file or directory with the
#     same name already exists."

set -euo pipefail

CSV=docs/reforge-history.csv
SOLUTION=Humans.slnx

FULL=false
if [ "${1:-}" = "--full" ]; then
  FULL=true
fi

ORIG_REF=$(git rev-parse --abbrev-ref HEAD 2>/dev/null || echo "main")

# Use the system temp dir but DO NOT name our variables TMP/TEMP/TMPDIR.
WORK_DIR=$(mktemp -d "${TMPDIR:-/tmp}/reforge-history-XXXXXX")
GAP_ROWS="$WORK_DIR/gap-rows.csv"
SNAPSHOT_WORKTREE="$WORK_DIR/checkout"
PUBLISH_FILE=""
SNAPSHOT_CREATED=false
cleanup() {
  local cleanup_status=$?
  if [ -n "$PUBLISH_FILE" ]; then
    rm -f -- "$PUBLISH_FILE"
  fi
  if [ "$SNAPSHOT_CREATED" = true ]; then
    if ! git worktree remove --force "$SNAPSHOT_WORKTREE" 2>/dev/null; then
      echo "Error: could not remove this run's worktree at $SNAPSHOT_WORKTREE; leaving it intact." >&2
      if [ "$cleanup_status" -eq 0 ]; then cleanup_status=1; fi
    fi
  fi
  if [ -d "$WORK_DIR" ]; then
    rm -- "$WORK_DIR"/* 2>/dev/null || true
    rmdir "$WORK_DIR" 2>/dev/null || true
  fi
  exit "$cleanup_status"
}
trap cleanup EXIT
> "$GAP_ROWS"


# Determine date range to process.
if [ "$FULL" = "true" ] || [ ! -f "$CSV" ]; then
  FULL=true
  RANGE="main"
else
  LAST_DATE=$(tail -n 1 "$CSV" | cut -d, -f1 | cut -dT -f1)
  if [ -z "$LAST_DATE" ]; then
    echo "Could not read last date from $CSV — falling back to --full"
    FULL=true
    RANGE="main"
  else
    # Find the last commit that's on or before LAST_DATE so we can use it as
    # an exclusive lower bound for the git-log range.
    LAST_COMMIT=$(tail -n 1 "$CSV" | cut -d, -f2)
    LAST_FULL=$(git rev-parse "$LAST_COMMIT" 2>/dev/null || echo "")
    if [ -z "$LAST_FULL" ]; then
      echo "Last commit $LAST_COMMIT in CSV not found in repo — falling back to --full"
      FULL=true
      RANGE="main"
    else
      RANGE="$LAST_FULL..main"
    fi
  fi
fi

# One line per day, oldest day first: the day, then its commits newest first. In incremental
# mode, keep only days strictly after LAST_DATE: newly merged commits can have older author
# dates even though they follow LAST_FULL in Git.
DAYS=$(git log --reverse --format="%ad %H" --date=format:"%Y-%m-%d" "$RANGE" 2>/dev/null \
  | awk -v after="$([ "$FULL" = "true" ] || echo "${LAST_DATE:-}")" '
      $1 > after { if (!seen[$1]++) order[++n] = $1; commits[$1] = $2 " " commits[$1] }
      END { for (i=1; i<=n; i++) print order[i], commits[order[i]] }
    ')

if [ -z "$DAYS" ]; then
  echo "No new days to snapshot."
  exit 0
fi

# Create the throwaway worktree that historical checkouts happen in. This
# never touches the caller's tree (see the header comment).
git worktree add --quiet --detach "$SNAPSHOT_WORKTREE" "$ORIG_REF"
SNAPSHOT_CREATED=true

TOTAL=$(echo "$DAYS" | wc -l)
N=0
OK=0
FAIL=0
SNAPSHOT_HEADER=""

# Snapshot one commit into $SNAP. Fails when the commit does not load.
snapshot_commit() {
  > "$SNAP"
  git -C "$SNAPSHOT_WORKTREE" checkout --quiet "$1" 2>/dev/null || return 1
  # Before 10c54bb4e the docs project compiled a shared source file it has no references for,
  # and Reforge refuses the whole solution over it. That project holds no code to measure, so
  # older checkouts get the same exclusion.
  local docs_project="$SNAPSHOT_WORKTREE/docs/docs.csproj"
  if [ -f "$docs_project" ] && ! grep -q 'Compile Remove' "$docs_project"; then
    sed -i '0,/<ItemGroup>/s||<ItemGroup><Compile Remove="../CultureInsensitiveTypes.cs" />|' "$docs_project"
  fi
  # Run reforge from INSIDE the throwaway worktree. reforge relays any command
  # to a running hot server when it finds a `.reforge-port` file — first next to
  # `--solution`, then by searching upward from the CWD. The throwaway worktree
  # has no port file, but the caller's repo does whenever `reforge serve` is
  # running there, so invoking from the caller's cwd would relay `snapshot` to a
  # server holding the caller's checkout and silently record rows for the wrong
  # commit. The subshell keeps the caller's cwd unchanged for the merge below.
  # Reforge 0.38+ refuses an unrestored solution, and every checkout here is
  # fresh, so restore each commit before snapshotting it. The audit is off because an advisory
  # published since would fail the restore of a commit that built on its day.
  local result=0
  ( cd "$SNAPSHOT_WORKTREE" && export NuGetAudit=false \
    && dotnet restore "$SNAPSHOT_WORKTREE/$SOLUTION" -v quiet >/dev/null 2>&1 \
    && reforge snapshot --solution "$SNAPSHOT_WORKTREE/$SOLUTION" --append "$SNAP" >/dev/null 2>&1 ) || result=1
  # The next checkout aborts on a dirty tree.
  git -C "$SNAPSHOT_WORKTREE" checkout --quiet HEAD -- . 2>/dev/null || true
  [ "$result" -eq 0 ] && [ -s "$SNAP" ] && [ -n "$(tail -n +2 "$SNAP")" ]
}

while read -r DAY COMMITS; do
  N=$((N+1))
  SNAP="$WORK_DIR/snap-$DAY.csv"
  TAKEN=""
  # A day whose last commit does not load is measured at the latest one that does.
  for COMMIT in $COMMITS; do
    if snapshot_commit "$COMMIT" </dev/null; then
      TAKEN="$COMMIT"
      break
    fi
    echo "[$N/$TOTAL] $DAY ${COMMIT:0:9} — does not load"
  done
  if [ -z "$TAKEN" ]; then
    echo "[$N/$TOTAL] $DAY — skipped, no commit loads"
    FAIL=$((FAIL+1))
    continue
  fi
  CURRENT_HEADER=$(head -1 "$SNAP")
  if [ -z "$SNAPSHOT_HEADER" ]; then
    SNAPSHOT_HEADER="$CURRENT_HEADER"
  elif [ "$CURRENT_HEADER" != "$SNAPSHOT_HEADER" ]; then
    echo "Error: snapshot schema changed during the run; existing CSV was preserved." >&2
    exit 1
  fi
  # Strip header (first line); append the data row to the gap accumulator.
  tail -n +2 "$SNAP" >> "$GAP_ROWS"
  OK=$((OK+1))
  echo "[$N/$TOTAL] $DAY ${TAKEN:0:9} — ok"
done <<< "$DAYS"

if [ "$OK" -eq 0 ]; then
  echo "Error: no snapshots succeeded; existing CSV was preserved." >&2
  exit 1
fi

# Merge existing rows only in incremental mode. Full rebuilds use the header
# from a successful snapshot, not the old schema or an empty failed snapshot.
HEADER="$SNAPSHOT_HEADER"

# A newer Reforge can add columns: existing rows get them blank. A column it dropped or renamed
# would lose data, so that stops here.
KEPT_ROWS="$WORK_DIR/kept-rows.csv"
if [ "$FULL" != "true" ] && ! awk -F, -v OFS=, -v header="$HEADER" '
    NR == 1 { n = split(header, want, ","); for (i=1; i<=NF; i++) at[$i] = i
              for (i=1; i<=n; i++) if (want[i] in at) kept++
              if (kept != NF) exit 1
              next }
    { line = ""; for (i=1; i<=n; i++) line = line (i > 1 ? OFS : "") ((want[i] in at) ? $(at[want[i]]) : ""); print line }
  ' "$CSV" > "$KEPT_ROWS"; then
  echo "Error: snapshot schema lacks a column of the CSV; existing CSV was preserved." >&2
  exit 1
fi

MERGED="$WORK_DIR/merged.csv"
{
  if [ "$FULL" != "true" ] && [ -f "$CSV" ]; then
    cat "$KEPT_ROWS"
  fi
  cat "$GAP_ROWS"
} | sort -t, -k1,1 | awk -F, '
    { date=substr($1,1,10); row[date]=$0 }
    END { for (d in row) print row[d] }
  ' | sort -t, -k1,1 > "$MERGED"

# Stage beside the destination so the final rename is atomic even when
# the system temp directory is on a different filesystem.
PUBLISH_FILE=$(mktemp "${CSV}.XXXXXX")
{
  echo "$HEADER"
  cat "$MERGED"
} > "$PUBLISH_FILE"
if [ -f "$CSV" ]; then
  chmod --reference="$CSV" "$PUBLISH_FILE"
else
  chmod 644 "$PUBLISH_FILE"
fi
mv -- "$PUBLISH_FILE" "$CSV"
PUBLISH_FILE=""

ROWS=$(($(wc -l < "$CSV") - 1))
echo "Done. ok=$OK fail=$FAIL — CSV has $ROWS rows ($(tail -n +2 "$CSV" | cut -d, -f1 | cut -dT -f1 | sort -u | wc -l) distinct days)."
