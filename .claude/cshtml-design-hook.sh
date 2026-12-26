#!/usr/bin/env bash
# cshtml-design-hook.sh — PreToolUse hook (Write, Edit, MultiEdit).
#
# Non-blocking reminder the first time a session writes or edits a .cshtml view under src/: looks come first,
# sketch before markup, have the screen looked at. Once per session, so routine edits stay silent; without a
# session id it fires for new files only.

set -euo pipefail

INPUT=$(cat)
TOOL=$(echo "$INPUT" | jq -r '.tool_name // ""')
case "$TOOL" in Write|Edit|MultiEdit) ;; *) exit 0 ;; esac

FILE=$(echo "$INPUT" | jq -r '.tool_input.file_path // ""')
FILE_FS=$(printf '%s' "$FILE" | tr '\\' '/')

# Only view files under src/ (skip build outputs and deliberate rule-violation examples).
echo "$FILE_FS" | grep -qiE '(^|/)src/.+\.cshtml$' || exit 0
echo "$FILE_FS" | grep -qiE '/(bin|obj)/|/Views/ScreenRules/Examples/' && exit 0

SESSION=$(echo "$INPUT" | jq -r '.session_id // ""' | tr -cd 'A-Za-z0-9_-')
if [ -n "$SESSION" ]; then
  MARK="${TMPDIR:-/tmp}/humans-view-reminder-$SESSION"
  [ ! -e "$MARK" ] || exit 0
  : >"$MARK" 2>/dev/null || true
else
  [ ! -f "$FILE_FS" ] || exit 0
fi

MSG='Changing a screen: looks come first (docs/design/DESIGN.md). Before markup, sketch two or three layouts and build the best-looking one, never the one with the least code (design-page skill). A row is for reading: edit a record in a dialog or on its page (R101). Build from the shared components (/Development/Components); where one is missing or ugly, fix it or build one once, never paste a block. Before done, run screen-review on local demo data: a look verdict of "redesign" means redraw, not patch. At most six screenshots on the PR, only of what changed, never from QA or a preview (R91).'

jq -nc --arg ctx "$MSG" '{hookSpecificOutput:{hookEventName:"PreToolUse",additionalContext:$ctx}}'
exit 0
