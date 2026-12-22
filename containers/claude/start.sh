#!/usr/bin/env bash
# Gets the repository ready, then runs the given command in it as Claude's GitHub identity.
set -euo pipefail
folder="/workspace/${REPOSITORY#*/}"

git config --global user.name "$(jq -r .name /run/github-token/identity.json)"
git config --global user.email "$(jq -r .email /run/github-token/identity.json)"
[[ -d "$folder/.git" ]] || git clone "https://github.com/$REPOSITORY.git" "$folder"
cd "$folder"
exec "$@"
