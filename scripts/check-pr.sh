#!/usr/bin/env bash
# Checks a pull request. Needs PR_TITLE, PR_BODY and BASE_SHA from the environment.
set -euo pipefail
status=0

if ! [[ "$PR_TITLE" =~ ^(feat|fix|refactor|test|docs|build|ci|chore)(\([a-z0-9-]+\))?!?:\ [^\ ].{0,70}$ ]]; then
  echo "::error::PR-1: title must look like 'feat(booking): refuse overlapping slots'"
  status=1
fi
if ! grep -qiE '(closes|fixes|resolves) #[0-9]+' <<<"$PR_BODY"; then
  echo "::error::PR-2: the description must link an issue, such as 'Closes #12'"
  status=1
fi

changed=$(git diff --numstat "$BASE_SHA"...HEAD -- . \
  ':(exclude)**/packages.lock.json' ':(exclude)**/Migrations/**' ':(exclude)infra/.terraform.lock.hcl' |
  awk '{ total += $1 + $2 } END { print total + 0 }')
if ((changed > 400)); then
  echo "::warning::PR-3: $changed changed lines, above the 400-line target. Split it, or say why not."
fi
exit "$status"
