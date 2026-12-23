#!/usr/bin/env bash
# Runs "Spec approved" again on every open pull request that closes an issue, because its approval may have changed.
# Needs ISSUE (a number), GH_REPO (owner/name) and GH_TOKEN from the environment.
set -euo pipefail

pull_requests=$(gh api --paginate "repos/$GH_REPO/pulls?state=open&per_page=100" |
  jq -r --arg issue "$ISSUE" \
    '.[] | select((.body // "") | test("(closes|fixes|resolves) #" + $issue + "\\b"; "i")) | "\(.number) \(.head.sha)"')

while read -r number commit; do
  [[ -n "$number" ]] || continue
  latest="repos/$GH_REPO/actions/workflows/spec-approved.yml/runs?event=pull_request&head_sha=$commit&per_page=1"
  run=$(gh api "$latest" --jq '.workflow_runs[0].id // empty')
  if [[ -z "$run" ]]; then
    echo "::warning::Pull request #$number has not run this check yet. Update its branch."
    continue
  fi
  # GitHub refuses to run a check again while it is still running.
  until [[ "$(gh api "repos/$GH_REPO/actions/runs/$run" --jq .status)" == completed ]]; do sleep 5; done
  gh api --method POST "repos/$GH_REPO/actions/runs/$run/rerun" >/dev/null
  echo "Running the check again on pull request #$number"
done <<<"$pull_requests"
