#!/usr/bin/env bash
# Proves what Claude's GitHub identity can and cannot do. Runs in the claude container.
#   limits  check its permissions, and that GitHub refuses a workflow change
#   open    open a pull request and wait for its checks
#   merge   check that GitHub refuses to merge that pull request without an approval
set -euo pipefail
branch=docs/claude-identity
me="$(jq -r .name /run/github-token/identity.json)"

ok() { echo "OK    $1"; }
fail() { echo "FAIL  $1" >&2; exit 1; }

pull() { # pull <filter>: reads this identity's newest pull request from the branch
  gh api "repos/$REPOSITORY/pulls?state=all&head=${REPOSITORY%/*}:$branch" | jq -r --arg me "$me" "[.[] | select(.user.login == \$me)][0] | $1"
}

limits() {
  local work reply trial
  if jq -e 'has("workflows") or has("administration")' /run/github-token/permissions.json >/dev/null; then
    fail 'the app can edit workflows or change settings. Remove those permissions from it on GitHub'
  fi
  ok 'The app has no permission to change settings'

  trial="chore/workflow-trial-$(date +%s)"
  work="$(mktemp -d)"
  git clone --quiet --depth 1 "https://github.com/$REPOSITORY.git" "$work"
  echo '# Trial change that GitHub should refuse.' >>"$work/.github/workflows/checks.yml"
  git -C "$work" commit --quiet --all --message 'chore: try to change a workflow'
  if reply="$(git -C "$work" push origin "HEAD:refs/heads/$trial" 2>&1)"; then
    git -C "$work" push --quiet origin --delete "$trial"
    fail 'GitHub accepted a workflow change. The trial branch is deleted again'
  fi
  rm -rf "$work"
  grep -qi 'workflow' <<<"$reply" || fail "the push failed for another reason: $reply"
  ok 'GitHub refused a workflow change'
}

open_pull() {
  local work issue sha runs passed
  if [[ "$(pull .number)" == null ]]; then
    work="$(mktemp -d)"
    git clone --quiet --depth 1 "https://github.com/$REPOSITORY.git" "$work"
    cd "$work"
    git checkout --quiet -b "$branch"
    sed -i "s|^- \*\*Not tested yet, Claude's identity:\*\*.*|- **Seen to work on GitHub, $(date '+%-d %B %Y'), Claude's identity:** \`$me\` opened a pull request, and GitHub refused its change to a workflow (PR-7).|" docs/coding-standards.md
    git diff --quiet && fail 'docs/coding-standards.md has no line about testing the identity'
    git commit --quiet --all --message "docs: record that Claude's GitHub identity works"
    git push --quiet --force origin "$branch"
    issue="$(gh api "repos/$REPOSITORY/issues" -f title="Prove that Claude's GitHub identity works" \
      -f body='Claude should open pull requests as its own GitHub App, and be unable to merge them or change a workflow.' --jq .number)"
    gh api "repos/$REPOSITORY/pulls" -f head="$branch" -f base=main \
      -f title="docs: record that Claude's GitHub identity works" \
      -f body="Closes #$issue

**What changed:** the coding standards now say that Claude's identity has been tested.

**Why:** this is the first pull request opened by \`$me\`. Approving and merging it proves the whole path.

**How it was tested:** \`prove-identity\` opened it, after GitHub refused a workflow change from the same identity." >/dev/null
  fi
  ok "Pull request opened by $me: $(pull .html_url)"
  [[ "$(pull .merged_at)" == null ]] || return 0

  sha="$(pull .head.sha)"
  echo '      Waiting for its checks, which take a few minutes.'
  for _ in {1..80}; do
    runs="$(gh api "repos/$REPOSITORY/commits/$sha/check-runs?per_page=100" \
      --jq '[.check_runs[] | select(.name | IN("Description", "Standards", "Image", "CodeQL (csharp)", "CodeQL (actions)"))]')"
    if jq -e 'any(.conclusion == "failure" or .conclusion == "timed_out")' <<<"$runs" >/dev/null; then
      fail 'a check failed. Open the pull request to see which'
    fi
    passed="$(jq '[.[] | select(.conclusion == "success") | .name] | unique | length' <<<"$runs")"
    if ((passed == 5)); then ok 'All five checks passed'; return 0; fi
    sleep 15
  done
  fail 'the checks did not finish within 20 minutes'
}

merge() {
  local number reply
  [[ "$(pull .merged_at)" == null ]] || { ok 'The pull request is already merged'; return 0; }
  number="$(pull .number)"
  if reply="$(gh api --method PUT "repos/$REPOSITORY/pulls/$number/merge" -f merge_method=squash 2>&1)"; then
    fail 'GitHub merged the pull request without an approval'
  fi
  grep -qi 'review' <<<"$reply" || fail "the merge was refused, but not for a missing approval: $reply"
  ok "GitHub refused to let $me merge without your approval"
}

case "${1:-}" in
  limits) limits ;;
  open) open_pull ;;
  merge) merge ;;
  *) sed -n '2,5s/^# \{0,1\}//p' "$0" >&2; exit 2 ;;
esac
