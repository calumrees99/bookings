#!/usr/bin/env bash
# Installs the pinned command line tools that scripts/check.sh needs, on Linux x64.
# Usage: scripts/install-tools.sh <directory on your PATH>
# To update a tool, change its version and its SHA-256 checksum together.
set -euo pipefail
bin="${1:?Give the directory to install into}"
mkdir -p "$bin"
bin="$(cd "$bin" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# fetch <url> <sha256> <program>
fetch() {
  local archive="$work/${1##*/}"
  curl --fail --silent --show-error --location --retry 3 --output "$archive" "$1"
  echo "$2  $archive" | sha256sum --check --quiet
  case "$archive" in
    *.zip) unzip -q -o "$archive" "$3" -d "$bin" ;;
    *) tar --extract --gzip --file "$archive" --directory "$bin" "$3" ;;
  esac
}

fetch https://releases.hashicorp.com/terraform/1.17.3/terraform_1.17.3_linux_amd64.zip \
  c020da3e2b9e6ab1484119034bfe4233aa2b1669fc10e2455edded020ccd0510 terraform
fetch https://github.com/terraform-linters/tflint/releases/download/v0.66.0/tflint_linux_amd64.zip \
  22be11cadc25cd02401e94c0ccc91aa63467debb8485c2a755d98f4c0a9d1e2e tflint
fetch https://github.com/rhysd/actionlint/releases/download/v1.7.12/actionlint_1.7.12_linux_amd64.tar.gz \
  8aca8db96f1b94770f1b0d72b6dddcb1ebb8123cb3712530b08cc387b349a3d8 actionlint
fetch https://github.com/betterleaks/betterleaks/releases/download/v2.0.3/betterleaks_2.0.3_linux_x64.tar.gz \
  08300905d9c526a19712779ba05084a734ed9fdcc633da72a8ec4a708a6ba2ac betterleaks
fetch https://github.com/aquasecurity/trivy/releases/download/v0.77.0/trivy_0.77.0_Linux-64bit.tar.gz \
  c9504e6ff8184b91e8e7266c84ad8538f76347f1e5488e07cb083855883cd9a6 trivy

pipx install checkov==3.4.15
pipx install zizmor==1.33.1
