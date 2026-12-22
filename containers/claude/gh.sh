#!/usr/bin/env bash
# Runs the GitHub CLI with the current token, which changes every 45 minutes.
set -euo pipefail
GH_TOKEN="$(cat /run/github-token/token)"
export GH_TOKEN
exec /usr/local/lib/gh/gh "$@"
