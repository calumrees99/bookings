#!/usr/bin/env bash
# Lists each Critical or High acceptance criterion that no file under tests names.
# With no arguments it reads every issue with the spec-approved label that was closed as completed.
# Given issue numbers, it reads only those, so a pull request can be checked for its own issue.
# Criteria that cannot have a test in the repository go in tests/ArchitectureTests/untested-criteria.txt with a reason.
# Needs GH_REPO (owner/name) and GH_TOKEN from the environment.
# Text from an issue is only searched. It is never run, and never printed, because Actions reads "::" commands.
set -euo pipefail
cd "$(dirname "$0")/.."
exceptions=tests/ArchitectureTests/untested-criteria.txt
number='^(S[0-9]+|I[0-9]+)\.[0-9]+$'
status=0

refuse() {
  echo "::error::$1"
  status=1
}

if (($# > 0)); then
  for issue in "$@"; do
    if ! [[ "$issue" =~ ^[0-9]+$ ]]; then
      echo "::error::Give issue numbers only, such as 12." >&2
      exit 2
    fi
  done
  issues=$(for issue in "$@"; do gh api "repos/$GH_REPO/issues/$issue"; done | jq -s .)
else
  issues=$(gh api --paginate "repos/$GH_REPO/issues?state=closed&labels=spec-approved&per_page=100" |
    jq -s 'add | map(select(.state_reason == "completed" and (has("pull_request") | not)))')
fi

# One line per table row under "Acceptance criteria": the issue, the first cell and the last cell.
rows=$(jq -r '.[] | .number as $issue | (.body // "") | gsub("\r"; "") | split("\n")
  | reduce .[] as $line ({inside: false, rows: []};
      if ($line | test("^#+ ")) then .inside = ($line | test("^#+ Acceptance criteria *$"))
      elif .inside and ($line | startswith("|")) then .rows += [$line]
      else . end)
  | .rows[] | split("|") | map(gsub("^\\s+|\\s+$"; "")) | select(length >= 4)
  | [$issue, .[1], .[-2]] | @tsv' <<<"$issues")

# Every criterion number that a file under tests names.
declare -A named=()
while IFS= read -r id; do
  [[ -n "$id" ]] && named[$id]=1
done < <(grep -rhoIE --exclude-dir=bin --exclude-dir=obj --exclude-dir=node_modules \
  --exclude="$(basename "$exceptions")" '\b[SI][0-9]+\.[0-9]+\b' tests || true)

declare -A untested=()
line_number=0
while IFS= read -r line || [[ -n "$line" ]]; do
  line_number=$((line_number + 1))
  [[ "$line" =~ ^[[:space:]]*(#|$) ]] && continue
  read -r id reason <<<"$line"
  if ! [[ "$id" =~ $number && -n "$reason" ]]; then
    refuse "line $line_number of $exceptions needs a criterion number, a space and the reason it has no test."
    continue
  fi
  untested[$id]=1
done <"$exceptions"

declare -A known=()
while IFS=$'\t' read -r issue id severity; do
  [[ -n "$issue" ]] || continue
  [[ "$id" =~ $number ]] && known[$id]=1
  [[ "$severity" == Critical || "$severity" == High ]] || continue
  if ! [[ "$id" =~ $number ]]; then
    refuse "issue #$issue has a $severity criterion whose number cannot be read."
  elif [[ -z "${named[$id]:-}" && -z "${untested[$id]:-}" ]]; then
    refuse "issue #$issue: $id ($severity) has no test. Name $id in a test, or give the reason in $exceptions."
  fi
done <<<"$rows"

for id in "${!untested[@]}"; do
  if [[ -n "${named[$id]:-}" ]]; then
    refuse "$id has a test now. Remove it from $exceptions."
  elif (($# == 0)) && [[ -z "${known[$id]:-}" ]]; then
    refuse "$id is in $exceptions but in no completed issue. Remove it from the file."
  fi
done
exit "$status"
