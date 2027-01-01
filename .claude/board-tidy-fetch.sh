#!/usr/bin/env bash
# Writes the board's open issues as text files for the board-tidy prompt. Claude's Read tool pages
# by line, so nothing here may be one long line of JSON.
# Usage: .claude/board-tidy-fetch.sh <out-dir>
set -euo pipefail
out="${1:?out dir}"
mkdir -p "$out/issues"
raw=$(mktemp -d)
trap 'rm -rf "$raw"' EXIT

gh api graphql --paginate --slurp -f query='
query($endCursor: String) {
  organization(login: "nobodies-collective") {
    projectV2(number: 1) {
      items(first: 50, after: $endCursor) {
        pageInfo { hasNextPage endCursor }
        nodes {
          id
          status: fieldValueByName(name: "Status") { ... on ProjectV2ItemFieldSingleSelectValue { name } }
          content {
            ... on Issue {
              number title url state stateReason createdAt updatedAt body
              repository { nameWithOwner }
              assignees(first: 5) { nodes { login } }
              labels(first: 20) { nodes { name } }
              comments(last: 10) { totalCount nodes { author { login } createdAt body } }
              timelineItems(itemTypes: [CROSS_REFERENCED_EVENT], last: 20) {
                nodes { ... on CrossReferencedEvent { willCloseTarget source {
                  ... on PullRequest { number url title state mergedAt repository { nameWithOwner } }
                } } }
              }
            }
          }
        }
      }
    }
  }
}' > "$raw/pages.json"

for repo in nobodies-collective/Humans peterdrier/Humans; do
  gh issue list -R "$repo" --state open --limit 5000 --json number,title,url,labels,createdAt
done | jq -s 'add' > "$raw/open.json"

jq '[.[].data.organization.projectV2.items.nodes[] | select(.content.number)
     | . + {ref: "\(.content.repository.nameWithOwner)#\(.content.number)",
            file: "\(.content.repository.nameWithOwner | split("/")[0])-\(.content.number).md"}]' \
  "$raw/pages.json" > "$raw/items.json"

{
  jq -r '"Items on the board: \(length). Open: \([.[] | select(.content.state == "OPEN")] | length)."' "$raw/items.json"
  printf '\n## Open issues on the board\n\nissue | status | item id | updated | assignees | labels | title\n'
  jq -r '.[] | select(.content.state == "OPEN")
    | [.ref, .status.name // "no status", .id, .content.updatedAt[:10],
       ([.content.assignees.nodes[].login] | join(", ")),
       ([.content.labels.nodes[].name] | join(", ")), .content.title] | join(" | ")' "$raw/items.json"
  printf '\n## Open issues missing from the board\n\nissue | created | labels | title\n'
  jq -r --slurpfile items "$raw/items.json" '
    ($items[0] | map(.content.url)) as $known | .[] | select(.url | IN($known[]) | not)
    | ["\(.url | split("/")[3:5] | join("/"))#\(.number)", .createdAt[:10],
       ([.labels[].name] | join(", ")), .title] | join(" | ")
    ' "$raw/open.json"
} > "$out/index.md"

while IFS= read -r file; do
  jq -r --arg file "$file" '.[] | select(.file == $file) | .status.name as $status | .ref as $ref | .content
    | "# \($ref): \(.title)\n\n\(.url)\nStatus: \($status // "none")\nCreated: \(.createdAt)\nUpdated: \(.updatedAt)",
      "\n## Pull requests that mention it\n",
      (.timelineItems.nodes[] | select(.source.number)
        | "- \(.source.repository.nameWithOwner)#\(.source.number) \(.source.state), merged \(.source.mergedAt // "never"), willCloseTarget=\(.willCloseTarget): \(.source.title)"),
      "\n## Body\n", (.body // ""),
      "\n## Last \(.comments.nodes | length) of \(.comments.totalCount) comments",
      (.comments.nodes[] | "\n### \(.author.login // "deleted user"), \(.createdAt)\n\n\(.body)")
    ' "$raw/items.json" > "$out/issues/$file"
done < <(jq -r '.[] | select(.content.state == "OPEN") | .file' "$raw/items.json")
