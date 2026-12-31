#!/usr/bin/env bash
# Moves every closed issue on the project board to Done (completed) or Won't do (not planned,
# duplicate). Fails when a closed issue is still in another column afterwards.
# Usage: DRY_RUN=true|false .claude/board-tidy-close.sh
set -euo pipefail
dry="${DRY_RUN:-false}"
summary="${GITHUB_STEP_SUMMARY:-/dev/null}"

# One tab-separated line per closed issue in the wrong column:
# project id, field id, item id, option id, issue, from, to.
strays() {
  local board
  # "|| return": set -e does not reach inside $(strays), and a failed read must not look like no strays.
  board=$(gh api graphql --paginate --slurp -f query='
    query($endCursor: String) {
      organization(login: "nobodies-collective") {
        projectV2(number: 1) {
          id
          field(name: "Status") { ... on ProjectV2SingleSelectField { id options { id name } } }
          items(first: 100, after: $endCursor) {
            pageInfo { hasNextPage endCursor }
            nodes {
              id
              status: fieldValueByName(name: "Status") { ... on ProjectV2ItemFieldSingleSelectValue { name } }
              content { ... on Issue { number state stateReason repository { nameWithOwner } } }
            }
          }
        }
      }
    }') || return 1
  jq -r '
    [.[].data.organization.projectV2] | .[0] as $p
    | ($p.field.options | map({(.name): .id}) | add) as $options
    | .[].items.nodes[]
    | select(.content.state == "CLOSED")
    | (if .content.stateReason == "COMPLETED" then "Done" else "Won\u0027t do" end) as $to
    | select(.status.name != $to)
    | [$p.id, $p.field.id, .id, ($options[$to] // error("No status \($to) on the board")),
       "\(.content.repository.nameWithOwner)#\(.content.number)", .status.name // "no status", $to]
    | @tsv' <<< "$board"
}

# Another pass picks up an issue that closed meanwhile, or a move the board shows late.
for pass in 1 2 3; do
  left=$(strays)
  if [ -z "$left" ]; then
    [ "$pass" -gt 1 ] || echo "No closed issue needed a move."
    exit 0
  fi
  if [ "$pass" = 1 ]; then
    if [ "$dry" = true ]; then echo "## Closed issues the script would move"; else echo "## Closed issues moved by the script"; fi >> "$summary"
  else
    sleep 5
  fi
  while IFS=$'\t' read -r project field item option issue from to; do
    if [ "$dry" != true ]; then
      gh api graphql -f project="$project" -f field="$field" -f item="$item" -f option="$option" -f query='
        mutation($project: ID!, $field: ID!, $item: ID!, $option: String!) {
          updateProjectV2ItemFieldValue(input: {projectId: $project, fieldId: $field, itemId: $item,
            value: {singleSelectOptionId: $option}}) { projectV2Item { id } }
        }' < /dev/null > /dev/null
    fi
    echo "- $issue: $from → $to" | tee -a "$summary"
  done <<< "$left"
  [ "$dry" != true ] || exit 0
done

left=$(strays)
[ -z "$left" ] || { echo "::error::Closed issues are still in the wrong column:"; cut -f5-7 <<< "$left"; exit 1; }
