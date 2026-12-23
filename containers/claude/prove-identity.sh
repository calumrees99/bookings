#!/usr/bin/env bash
# Proves what Claude's GitHub identity can and cannot do. Runs in the claude container.
#   limits  check its permissions, and that GitHub refuses a workflow change
#   open    open two pull requests, one that changes a guardrail and one that does not
#   guard   check that GitHub refuses to merge the guardrail one without approval
#   auto    check that the ordinary one merges by itself
set -euo pipefail
guard=docs/guardrail-trial
ordinary=docs/auto-merge-trial
me="$(jq -r .name /run/github-token/identity.json)"

ok() { echo "OK    $1"; }
fail() { echo "FAIL  $1" >&2; exit 1; }

pull() { # pull <filter>: reads this identity's newest pull request from $branch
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

propose() { # propose <file> <title> <reason> <criterion>: opens an issue and a pull request for the edited file
  local issue body
  issue="$(gh api "repos/$REPOSITORY/issues" -f title="$2" -f body="$3" --jq .number)"
  body="### Kind of work

Factory or housekeeping

### What is needed, and why

$3

### Acceptance criteria

| No. | Given, when, then | If it fails |
| --- | --- | --- |
| I$issue.1 | $4 | High |"
  gh api --method PATCH "repos/$REPOSITORY/issues/$issue" -f body="$body" >/dev/null
  git checkout --quiet -b "$branch"
  git commit --quiet --message "docs: $2" -- "$1"
  git push --quiet --force origin "$branch"
  gh api "repos/$REPOSITORY/pulls" -f head="$branch" -f base=main -f title="docs: $2" -f body="Closes #$issue

**What changed:** one line in \`$1\`.

**Why:** $3

**How it was tested:** \`prove-identity\` opened this to test GitHub's rules. Nothing else depends on it." >/dev/null
  echo "      Read this issue and add the spec-approved label: https://github.com/$REPOSITORY/issues/$issue"
}

open_pulls() {
  local work
  work="$(mktemp -d)"
  git clone --quiet --depth 1 "https://github.com/$REPOSITORY.git" "$work"
  cd "$work"

  branch="$guard"
  if [[ "$(pull .number)" == null ]]; then
    sed -i "s|^- \*\*Not tested yet, Claude's identity:\*\*.*|- **Seen to work on GitHub, $(date '+%-d %B %Y'), Claude's identity:** GitHub refused a workflow change from \`$me\`, and refused to merge this line without Calum's approval (PR-5, PR-7).|" docs/coding-standards.md
    git diff --quiet && fail 'docs/coding-standards.md has no line about testing the identity'
    propose docs/coding-standards.md "record that guardrail changes need approval" \
      "The coding standards are a guardrail, so this change should wait for Calum's approval." \
      "Given a change to a guardrail, when its checks pass, then it does not merge until Calum approves it"
  fi
  ok "Guardrail pull request opened by $me: $(pull .html_url)"

  git checkout --quiet main
  branch="$ordinary"
  if [[ "$(pull .number)" == null ]]; then
    sed -i '/^This has not been seen to work on GitHub yet\.$/,+1d' README.md
    git diff --quiet && fail 'README.md has no line about auto-merge'
    propose README.md "record that pull requests merge by themselves" \
      "The README is not a guardrail, so this change should merge without anyone's help." \
      "Given a change to an ordinary file, when its checks pass, then it merges by itself"
  fi
  ok "Ordinary pull request opened by $me: $(pull .html_url)"
}

guard() {
  local number sha runs passed reply
  branch="$guard"
  if [[ "$(pull .merged_at)" != null ]]; then ok 'The guardrail pull request is already merged'; return 0; fi
  number="$(pull .number)"
  sha="$(pull .head.sha)"
  echo '      Waiting for the label on both issues, and for the checks. The checks take a few minutes.'
  for _ in {1..240}; do
    runs="$(gh api "repos/$REPOSITORY/commits/$sha/check-runs?per_page=100" \
      --jq '[.check_runs[] | select(.name | IN("Description", "Standards", "Image", "CodeQL (csharp)", "CodeQL (actions)", "Spec approved"))]')"
    if jq -e 'any(.name != "Spec approved" and (.conclusion == "failure" or .conclusion == "timed_out"))' <<<"$runs" >/dev/null; then
      fail 'a check failed. Open the guardrail pull request to see which'
    fi
    passed="$(jq '[.[] | select(.conclusion == "success") | .name] | unique | length' <<<"$runs")"
    if ((passed == 6)); then break; fi
    sleep 15
  done
  ((passed == 6)) || fail 'the checks did not all pass within an hour'
  ok 'Every check passed on the guardrail pull request'

  if reply="$(gh api --method PUT "repos/$REPOSITORY/pulls/$number/merge" -f merge_method=squash -f sha="$sha" 2>&1)"; then
    fail 'GitHub merged a guardrail change without approval, so the rule does not work as expected'
  fi
  grep -qi 'review' <<<"$reply" || fail "the merge was refused, but not for a missing approval: $reply"
  ok 'GitHub refused to merge the guardrail change without your approval'
}

auto() {
  branch="$ordinary"
  echo '      Waiting for the ordinary pull request to merge by itself.'
  for _ in {1..240}; do
    if [[ "$(pull .merged_at)" != null ]]; then ok 'The ordinary pull request merged by itself'; return 0; fi
    sleep 15
  done
  fail 'the ordinary pull request did not merge within an hour'
}

case "${1:-}" in
  limits) limits ;;
  open) open_pulls ;;
  guard) guard ;;
  auto) auto ;;
  *) sed -n '2,6s/^# \{0,1\}//p' "$0" >&2; exit 2 ;;
esac
