#!/usr/bin/env bash
# Posts the screenshots of a local.sh run as one comment on a PR; a re-run replaces the earlier comment.
# Usage: tools/look-audit/publish.sh <pr-number> <outName> <name>-<desktop|mobile>[:<screen>|:crop]...
# At most 6 images, each one picked because it shows what the PR changed. Captures left out are described in text.
# Refuses unless every picture is of local.sh's own demo or a throwaway one (R91: this repo is public, QA, previews and
# production show real people, and a demo that somebody looks around in can hold what they typed). A guard against
# accidents, not against someone who writes report.json by hand. Needs gh 2.99 or later (`gh pr comment --attach`).
set -euo pipefail

usage='Usage: publish.sh <pr-number> <outName> <name>-<desktop|mobile>[:<screen>|:crop]...'
pr=${1:?$usage}
name=${2:?$usage}
here=$(cd "$(dirname "$0")" && pwd)
dir="$here/out/$name"
[ -f "$dir/report.json" ] || { echo "No report.json in $dir. Run local.sh first."; exit 1; }
cd "$dir"
marker='<!-- screen-shots -->'

# Checks the run and writes the comment body; prints the images it references, one per line.
images=$(node - "$marker" "${@:3}" <<'EOF'
const fs = require('fs');
const [marker, ...picks] = process.argv.slice(2);
const fail = msg => { console.error(msg); process.exit(1); };
const r = JSON.parse(fs.readFileSync('report.json', 'utf8'));
const host = (() => { try { return new URL(r.baseUrl).hostname; } catch { return ''; } })();
if (!['localhost', '127.0.0.1', '[::1]'].includes(host)) fail(`Refused: the run was against ${r.baseUrl}, not localhost (R91).`);
// shoot.mjs marks what came from a demo nobody typed in. Any other app can hold anything.
const others = r.pages.filter(p => p.fromDemo !== true).map(p => p.name);
if (others.length || !r.pages.length) fail(`Refused: not from local.sh's own demo: ${[...new Set(others)].join(', ') || 'the run has no pages'} (R91). Capture with local.sh.`);

// A reviewer looks at a handful of images; more is noise, not coverage.
const CAP = 6;
const caps = r.pages.map(c => ({ ...c, id: `${c.name}-${c.label}`, screens: c.images.parts?.length ?? 1 }));
const screen = (c, n) => n === 'crop' ? c.images.crop : c.images.parts ? c.images.parts[n - 1] : n === '1' ? c.images.full : undefined;
const choices = `Pick <capture>[:<screen>|:crop] from: ${caps.map(x => `${x.id} (${x.screens}${x.images.crop ? ', crop' : ''})`).join(', ')}.`;
// Picking is the caller's job: only images of what the PR changed belong in the comment.
if (!picks.length) fail(`Refused: name the images that show what the PR changed, at most ${CAP}. ${choices}`);
if (new Set(picks).size > CAP) fail(`Refused: ${new Set(picks).size} images picked; the comment shows at most ${CAP}.`);
const chosen = [...new Set(picks)].map(p => {
  const [id, n = '1'] = p.split(':');
  const c = caps.find(x => x.id === id);
  const file = c && screen(c, n);
  if (!file) fail(`No image ${p}. ${choices}`);
  return { id, file };
});

const shownCaps = new Set(chosen.map(x => x.id)).size;
const body = [marker, '## Screens', '',
  `Local demo data, ${r.startedAt.slice(0, 16).replace('T', ' ')} UTC. Desktop 1440px; phone 390px for member pages.` +
  ` ${shownCaps} of ${caps.length} captures shown, picked for what the PR changed; the rest are described. Facts are measurements to check against the image, not verdicts.`, ''];
for (const page of [...new Set(caps.map(p => p.name))]) {
  const pageCaps = caps.filter(p => p.name === page);
  body.push(`### ${page}`, '', `\`${pageCaps[0].route}\` as ${pageCaps[0].persona}`, '');
  for (const c of pageCaps) {
    const files = chosen.filter(x => x.id === c.id).map(x => x.file);
    body.push(`**${c.label}**, HTTP ${c.status}${c.landed !== c.route ? `, landed on \`${c.landed}\`` : ''}, ${c.screens} ${c.screens === 1 ? 'screen' : 'screens'}`, '');
    body.push(files.length
      ? files.map(i => `![${i}](./${i})`).join(' ')
      : `Not shown: \`${c.id}\`, titled "${c.title}", ${c.facts.length} ${c.facts.length === 1 ? 'fact' : 'facts'}.`, '');
    if (c.facts.length) {
      body.push(`<details><summary>${c.facts.length} facts</summary>`, '');
      body.push(...c.facts.slice(0, 12).map(f => `- ${f.rule} ${f.what}: \`${f.el}\`${f.part ? ` (part ${f.part})` : ''}`));
      if (c.facts.length > 12) body.push(`- and ${c.facts.length - 12} more in the run's \`index.md\``);
      body.push('', '</details>', '');
    }
  }
}
let text = body.join('\n');
if (text.length > 60000) text = text.replace(/<details>[\s\S]*?<\/details>\n/g, '') + '\nFacts left out: the comment would be too long. See `index.md`.';
fs.writeFileSync('comment.md', text);
console.log(chosen.map(x => x.file).join('\n'));
EOF
)

repo=$(gh pr view "$pr" --json url -q .url | sed -E 's#https://github.com/([^/]+/[^/]+)/pull/.*#\1#')
attach=()
while IFS= read -r img; do [ -n "$img" ] && attach+=(--attach "./$img"); done <<<"$images"
url=$(gh pr comment "$pr" -R "$repo" --body-file comment.md "${attach[@]}")
echo "$url"

# Replace: delete this marker's earlier comments, keeping the one just posted.
new_id=${url##*issuecomment-}
for id in $(gh api "repos/$repo/issues/$pr/comments" --paginate -q ".[] | select(.body | startswith(\"$marker\")) | .id"); do
  [ "$id" = "$new_id" ] || gh api -X DELETE "repos/$repo/issues/comments/$id" >/dev/null
done
