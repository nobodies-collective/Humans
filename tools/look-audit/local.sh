#!/usr/bin/env bash
# Captures pages of the demo in this checkout (tests/Humans.DemoData): starts it, shoots, stops it again, also on failure.
# Usage: tools/look-audit/local.sh [--fresh] [--lang <culture>] <outName> <person> <name=page>... [<person> <name=page>...]
# The demo keeps its data, so only the first run is slow; --fresh makes it again. It stops nothing it did not start.
# Needs Docker, the .NET SDK and Node; run `npm install` and `npx playwright install chromium` in tools/look-audit once.
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
fresh=""
lang="en"
while :; do
  case "${1:-}" in
    --fresh) fresh="--fresh"; shift ;;
    --lang) lang="${2:?--lang needs a culture}"; shift 2 ;;
    *) break ;;
  esac
done
if [ $# -lt 3 ]; then
  sed -n '3p' "$0"
  exit 1
fi
[ -d "$here/node_modules/playwright" ] || { echo "Run 'npm install' and 'npx playwright install chromium' in $here first."; exit 1; }

demo="$root/tests/Humans.DemoData"
log="$here/out/$1.app.log"
list="$here/out/$1.pages.json"
mkdir -p "$here/out"
rm -f "$list"
demo_pid=""

cleanup() {
  if [ -n "$demo_pid" ]; then kill "$demo_pid" 2>/dev/null || true; wait "$demo_pid" 2>/dev/null || true; fi
}
trap cleanup EXIT
trap 'exit 130' INT TERM

start=$SECONDS
echo "Building Humans.DemoData"
dotnet build "$demo/Humans.DemoData.csproj" -v quiet -nologo >"$log" 2>&1 || { grep -E ' error ' "$log" | head -20; exit 1; }

echo "Starting the demo; its first start takes minutes (log: $log)"
# A demo of its own: what people typed in theirs must not end up on a PR (R91).
# The program itself, not `dotnet run`: killing `dotnet run` on Windows leaves the program running.
dotnet "$demo/bin/Debug/net10.0/Humans.DemoData.dll" --name pictures $fresh --pages "$list" >"$log" 2>&1 &
demo_pid=$!
for i in $(seq 1800); do
  # Written once the demo answers.
  [ -f "$list" ] && break
  if ! kill -0 "$demo_pid" 2>/dev/null; then echo "The demo stopped:"; tail -n 30 "$log"; exit 1; fi
  if [ "$i" = 1800 ]; then echo "The demo did not open in 30 minutes:"; tail -n 30 "$log"; exit 1; fi
  sleep 1
done
echo "Demo open after $((SECONDS - start))s; shooting"

# Git Bash rewrites "name=/path" arguments into Windows paths; the routes must reach node as typed.
cd "$here"
MSYS_NO_PATHCONV=1 LOOK_AUDIT_DEMO="out/$1.pages.json" node shoot.mjs --lang "$lang" "$@"
echo "Done in $((SECONDS - start))s: $here/out/$1/index.md"
