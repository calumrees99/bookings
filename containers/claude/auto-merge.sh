#!/usr/bin/env bash
# Sets every open pull request to merge by itself, and brings it up to date when main moves on.
# GitHub still refuses any merge that the ruleset does not allow, such as a guardrail change without approval.
# Leaves alone drafts, and pull requests from outside this repository.
# Does nothing until Set-GitHubGuardrails.ps1 -AutoMerge allows auto-merge.
# shellcheck disable=SC2016 # GraphQL fills in the variables in these queries, not the shell.
set -euo pipefail

change() { # change <mutation> <extra input> <pull request id> [commit]
  gh api graphql --silent -f id="$3" ${4:+-f commit="$4"} \
    -f query="mutation(\$id: ID!${4:+, \$commit: GitObjectID!}) { $1(input: {pullRequestId: \$id$2}) { clientMutationId } }"
}

look() {
  local reply number id state automatic commit
  reply="$(gh api graphql -f owner="${REPOSITORY%/*}" -f name="${REPOSITORY#*/}" -f query='
    query($owner: String!, $name: String!) { repository(owner: $owner, name: $name) {
      autoMergeAllowed
      pullRequests(states: OPEN, baseRefName: "main", first: 50) { nodes {
        number id isDraft isCrossRepository mergeStateStatus headRefOid autoMergeRequest { enabledAt } } } } }')" || return 0

  while read -r number id state automatic commit; do
    if [[ "$state" == BEHIND ]]; then
      echo "Pull request $number: bringing it up to date with main"
      change updatePullRequestBranch ', expectedHeadOid: $commit' "$id" "$commit" || true
    fi
    if [[ "$automatic" == true ]]; then continue; fi
    if [[ "$state" == CLEAN ]]; then
      # GitHub has nothing left to wait for, so it refuses auto-merge and wants a plain merge.
      echo "Pull request $number: merging, because every rule is already met"
      change mergePullRequest ', mergeMethod: SQUASH, expectedHeadOid: $commit' "$id" "$commit" || true
    else
      echo "Pull request $number: setting it to merge by itself"
      change enablePullRequestAutoMerge ', mergeMethod: SQUASH' "$id" || true
    fi
  done < <(jq -r '.data.repository | select(.autoMergeAllowed) | .pullRequests.nodes[]
    | select((.isDraft or .isCrossRepository) | not)
    | [.number, .id, .mergeStateStatus, (.autoMergeRequest != null), .headRefOid] | join(" ")' <<<"$reply")
}

while true; do
  look
  sleep 30
done
