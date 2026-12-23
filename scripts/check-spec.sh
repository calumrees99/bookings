#!/usr/bin/env bash
# Checks that every issue a pull request closes has an approved specification.
# Needs PR_BODY, APPROVER (a GitHub login), GH_REPO (owner/name) and GH_TOKEN from the environment.
set -euo pipefail
label='spec-approved'
status=0

refuse() {
  echo "::error::$1: $2"
  status=1
}

# SPC-1: the approver added the label by hand, and nobody has edited the specification since.
check_approval() {
  local issue=$1 details=$2 approval actor app approved_at edited_at
  if ! jq -e --arg label "$label" 'any(.labels[]; .name == $label)' <<<"$details" >/dev/null; then
    refuse SPC-1 "issue #$issue does not have the $label label. $APPROVER adds it after reading the specification."
    return
  fi
  approval=$(gh api --paginate "repos/$GH_REPO/issues/$issue/events?per_page=100" |
    jq -rs --arg label "$label" 'add | map(select(.event == "labeled" and .label.name == $label)) | last
      | [.actor.login, .performed_via_github_app.slug // "none", .created_at] | join(" ")')
  read -r actor app approved_at <<<"$approval"
  if [[ "$actor" != "$APPROVER" || "$app" != none ]]; then
    refuse SPC-1 "the $label label on issue #$issue was added by $actor (app: $app). $APPROVER must remove it and add it by hand."
    return
  fi
  # shellcheck disable=SC2016 # GraphQL fills in these variables, not the shell.
  edited_at=$(gh api graphql -F owner="${GH_REPO%/*}" -F name="${GH_REPO#*/}" -F number="$issue" \
    -f query='query($owner: String!, $name: String!, $number: Int!) {
      repository(owner: $owner, name: $name) { issue(number: $number) { lastEditedAt } } }' |
    jq -r '.data.repository.issue | if has("lastEditedAt") then .lastEditedAt // "" else error("no edit time") end')
  if [[ "$edited_at" > "$approved_at" ]]; then
    refuse SPC-1 "issue #$issue was edited after it was approved. $APPROVER must read it again, then remove and add the $label label."
  fi
}

# SPC-2: the acceptance criteria table can be read by a script.
check_criteria() {
  local issue=$1 details=$2 rows row ids repeated
  local format="^\| *(S[0-9]+|I$issue)\.[0-9]+ *\| *Given .+, when .+, then .+ *\| *(Critical|High|Medium|Low) *\|\$"
  rows=$(jq -r '.body // ""' <<<"$details" | tr -d '\r' |
    awk '/^#+ /{ inside = ($0 ~ /^#+ Acceptance criteria *$/); next } inside && /^\|/' |
    grep -vE '^\|( *No\. *\||[-: |]+$)' || true)
  if [[ -z "$rows" ]]; then
    refuse SPC-2 "issue #$issue has no rows in an 'Acceptance criteria' table."
    return
  fi
  while IFS= read -r row; do
    if ! [[ "$row" =~ $format ]]; then
      refuse SPC-2 "a criterion in issue #$issue is not '| I$issue.1 | Given ..., when ..., then ... | High |'."
    fi
  done <<<"$rows"
  ids=$(cut -d '|' -f 2 <<<"$rows" | tr -d ' ')
  repeated=$(sort <<<"$ids" | uniq -d)
  if [[ -n "$repeated" ]]; then
    refuse SPC-2 "issue #$issue uses a criterion number more than once."
  fi
}

issues=$(grep -oiE '(closes|fixes|resolves) #[0-9]+' <<<"$PR_BODY" | grep -oE '[0-9]+' | sort -un || true)
if [[ -z "$issues" ]]; then
  refuse SPC-1 "the description must link an issue with an approved specification, such as 'Closes #12'"
fi
for issue in $issues; do
  details=$(gh api "repos/$GH_REPO/issues/$issue")
  if ! jq -e '.state == "open" and (has("pull_request") | not)' <<<"$details" >/dev/null; then
    refuse SPC-1 "#$issue is not an open issue. Each piece of work needs its own."
    continue
  fi
  check_approval "$issue" "$details"
  check_criteria "$issue" "$details"
done
exit "$status"
