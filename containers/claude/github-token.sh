#!/usr/bin/env bash
# Turns the GitHub App's private key into tokens that last one hour and reach one repository.
#   register <code>  save the new app's key, and print the app's name
#   slug             print the app's name, or fail if there is no app yet
#   installed        print yes if the app is installed on the repository
#   wait             wait until the app is installed on the repository, then make a token
#   serve            keep a fresh token available
#   fresh            succeed if the token still has time left
set -euo pipefail
umask 077
api="${GITHUB_API_URL:-https://api.github.com}"
key=/var/lib/github-key
out=/run/github-token

call() { # call <method> <path> <bearer token> [json body]
  curl --silent --show-error --fail-with-body --retry 3 --request "$1" \
    --header "Authorization: Bearer $3" --header 'Accept: application/vnd.github+json' \
    ${4:+--data "$4"} "$api$2"
}

base64url() { openssl base64 -A | tr '+/' '-_' | tr -d '='; }

app_token() {
  local now unsigned
  now="$(date +%s)"
  unsigned="$(printf '{"alg":"RS256","typ":"JWT"}' | base64url).$(
    printf '{"iat":%d,"exp":%d,"iss":"%s"}' "$((now - 60))" "$((now + 540))" "$(jq -r .id "$key/app.json")" | base64url)"
  printf '%s.%s' "$unsigned" "$(printf '%s' "$unsigned" | openssl dgst -sha256 -sign "$key/app.pem" | base64url)"
}

register() {
  local reply
  reply="$(curl --silent --show-error --fail-with-body --request POST \
    --header 'Accept: application/vnd.github+json' "$api/app-manifests/$1/conversions")"
  jq -er .pem <<<"$reply" >"$key/app.pem"
  jq -e '{id, slug}' <<<"$reply" >"$key/app.json"
  slug
}

slug() { [[ -s "$key/app.pem" ]] && jq -er .slug "$key/app.json"; }

mint() {
  local app installation reply token name id
  app="$(app_token)"
  installation="$(call GET "/repos/$REPOSITORY/installation" "$app" | jq -er .id)" || return 1
  # Asking for one repository keeps the token narrow even if the app is installed on others.
  reply="$(call POST "/app/installations/$installation/access_tokens" "$app" \
    "$(jq -nc --arg name "${REPOSITORY#*/}" '{repositories: [$name]}')")" || return 1
  token="$(jq -er .token <<<"$reply")" || return 1
  if [[ ! -s "$out/identity.json" ]]; then
    name="$(slug)[bot]"
    id="$(call GET "/users/$(jq -rn --arg name "$name" '$name | @uri')" "$token" | jq -er .id)" || return 1
    jq -n --arg name "$name" --arg email "$id+$name@users.noreply.github.com" '{$name, $email}' >"$out/identity.new"
    mv "$out/identity.new" "$out/identity.json"
  fi
  jq .permissions <<<"$reply" >"$out/permissions.json"
  printf '%s' "$token" >"$out/token.new"
  mv "$out/token.new" "$out/token"
}

# Uses the clock rather than one long sleep, so a laptop that wakes up gets a new token within a minute.
newer_than() { [[ -n "$(find "$out/token" -mmin "-$1" 2>/dev/null)" ]]; }

case "${1:-}" in
  register) register "${2:?Give the code from GitHub}" ;;
  slug) slug ;;
  installed) if call GET "/repos/$REPOSITORY/installation" "$(app_token)" >/dev/null 2>&1; then echo yes; fi ;;
  wait)
    for _ in {1..120}; do
      if mint 2>/dev/null; then exit 0; fi
      sleep 5
    done
    echo "The app was not installed on $REPOSITORY within 10 minutes." >&2
    exit 1
    ;;
  serve)
    while true; do
      newer_than 45 || mint || echo 'GitHub gave no token. Trying again in 20 seconds.' >&2
      sleep 20
    done
    ;;
  fresh) newer_than 58 ;;
  *) sed -n '2,9s/^# \{0,1\}//p' "$0" >&2; exit 2 ;;
esac
