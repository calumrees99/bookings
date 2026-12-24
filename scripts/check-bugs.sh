#!/usr/bin/env bash
# Fails while an open fault is critical or high, or nobody has said how serious it is yet.
# Seriousness comes from the answer in the issue form and from a critical, high, medium or low label.
# If they differ the higher one counts, because anyone can write an issue but only the owner can label it.
# Needs GH_REPO (owner/name) and GH_TOKEN from the environment.
# Text from an issue is only searched. It is never run, and never printed, because Actions reads "::" commands.
set -euo pipefail

blocking=$(gh api --paginate "repos/$GH_REPO/issues?state=open&per_page=100" | jq -rs '
  def answer($question): (.body // "") | gsub("\r"; "") | split("\n") | map(gsub("^\\s+|\\s+$"; "")) as $lines
    | ($lines | index(["### " + $question])) as $at
    | if $at == null then "" else ($lines[$at + 1:] | map(select(. != "")) | first // "") end;
  def rank: ascii_downcase | {critical: 4, high: 3, medium: 2, low: 1}[.] // 0;
  def name: ["none", "low", "medium", "high", "critical"][.];
  add // [] | .[] | select((has("pull_request") | not) and answer("Kind of work") == "Fault")
  | ([(answer("How serious is a fault?") | split(" ") | first // "" | rank), (.labels[].name | rank)] | max) as $level
  | select($level == 0 or $level >= 3)
  | "\(.html_url) \($level | name)"')

status=0
while read -r url level; do
  [[ -n "$url" ]] || continue
  if [[ "$level" == none ]]; then
    echo "::error::$url is an open fault that nobody has rated yet. Add a critical, high, medium or low label."
  else
    echo "::error::$url is an open $level fault. Fix it, or close it if it is not real."
  fi
  status=1
done <<<"$blocking"
exit "$status"
