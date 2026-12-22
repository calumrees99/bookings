#!/usr/bin/env bash
# Every check that can run on a laptop. GitHub Actions calls this same script.
set -euo pipefail
cd "$(dirname "$0")/.."

dotnet restore --locked-mode
dotnet format --verify-no-changes --no-restore
dotnet build --no-restore
dotnet test --project tests/ArchitectureTests --no-build
dotnet test --project tests/UnitTests --no-build \
  --coverlet --coverlet-include "[Domain]*" --coverlet-threshold 90 --coverlet-threshold-type branch
if [[ -d tests/IntegrationTests ]]; then
  dotnet test --project tests/IntegrationTests --no-build \
    --coverlet --coverlet-include "[Web]*" --coverlet-include "[Infrastructure]*" --coverlet-threshold 80 --coverlet-threshold-type line
fi

terraform fmt -check -recursive infra
terraform -chdir=infra init -backend=false -input=false -lockfile=readonly
terraform -chdir=infra validate
tflint --chdir=infra --config="$PWD/${TFLINT_CONFIG:-.tflint.hcl}"
checkov --directory . --config-file .checkov.yaml

actionlint
# Set ZIZMOR_OFFLINE=true when there is no GitHub token.
zizmor .github/workflows
betterleaks git --no-banner .
