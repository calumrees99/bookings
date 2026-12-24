#!/usr/bin/env bash
# Tests a built image the way a customer uses the website, so that the image that passes is the one released (CON-4).
# Usage: scripts/test-image.sh <image>, such as scripts/test-image.sh bookings:check
#
# It starts the image with an empty database from compose.yaml, under a project name of its own, so a copy that is
# already running is left alone. It never builds an image. It runs tests/EndToEndTests against it and removes every
# container, volume and network it made, even after a failure. A failed run keeps screenshots and container logs in
# test-results/end-to-end, which git ignores.
set -euo pipefail
image="${1:?Give the image to test, such as bookings:check}"
cd "$(dirname "$0")/.."

limit_seconds=600
start_limit_seconds=180
project="bookings-e2e-$(od -An -N4 -tx4 /dev/urandom | tr -d ' \n')"
results="${E2E_RESULTS:-$PWD/test-results/end-to-end}/$project"
started=$SECONDS

compose() {
  WEB_IMAGE="$image" WEB_PORT=0 docker compose --file compose.yaml --project-name "$project" "$@"
}

fail() {
  echo "test-image: $*" >&2
  exit 1
}

finish() {
  local status=$?
  if ((status != 0)); then
    mkdir -p "$results"
    compose logs --no-color --timestamps >"$results/containers.log" 2>&1 || true
    echo "test-image: failed. Screenshots and logs are in $results" >&2
  fi
  if ! compose down --volumes --remove-orphans --timeout 0 >/dev/null 2>&1; then
    echo "test-image: could not remove the containers, volumes and network of $project" >&2
    status=1
  fi
  if ((status == 0)); then
    rm -rf "$results"
  fi
  exit "$status"
}

# The exact image to test. A name that is not on this computer is pulled, never built.
image_id="$(docker image inspect --format '{{.Id}}' "$image" 2>/dev/null)" ||
  { docker pull --quiet "$image" >/dev/null && image_id="$(docker image inspect --format '{{.Id}}' "$image")"; } ||
  fail "there is no image called $image"

# The tests are built before anything starts, so that a mistake in them leaves nothing to clean up.
dotnet build tests/EndToEndTests --nologo --verbosity quiet

trap finish EXIT
trap 'exit 130' INT TERM
mkdir -p "$results"

echo "test-image: starting $image as $project"
compose up --detach --no-build --quiet-pull

for service in migrate web; do
  container="$(compose ps --all --quiet "$service")"
  used="$(docker inspect --format '{{.Image}}' "$container")"
  [[ "$used" == "$image_id" ]] || fail "$service runs $used, not $image ($image_id)"
done

site="http://$(compose port web 8080)"
until curl --silent --fail --output /dev/null "$site/health"; do
  [[ -n "$(compose ps --status running --quiet web)" ]] || fail "the website stopped before it was healthy"
  ((SECONDS - started < start_limit_seconds)) || fail "the website was not healthy within $start_limit_seconds seconds"
  sleep 1
done

echo "test-image: testing $site"
ENDTOEND_SITE="$site" ENDTOEND_RESULTS="$results" dotnet test --project tests/EndToEndTests --no-build \
  --timeout "$((limit_seconds - (SECONDS - started)))s"

took=$((SECONDS - started))
((took < limit_seconds)) || fail "the run took $took seconds, and must take less than $limit_seconds"
echo "test-image: passed in $took seconds"
