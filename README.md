# Bookings

A website, booking system and CRM for a tradesman. This is a proof of concept with no real customers, and must never hold real customer data.

C# on .NET 10 with Blazor, SQL Server, and Terraform for Azure. So far it is a starter project: the features are not built yet.

## Check your change

On Linux x64 with the .NET 10 SDK and pipx:

```bash
scripts/install-tools.sh ~/.local/bin
tflint --chdir=infra --config="$PWD/.tflint.hcl" --init
scripts/check.sh
```

GitHub Actions runs the same script on every pull request, then scans the container image and runs CodeQL.

The rules are in [docs/coding-standards.md](docs/coding-standards.md). `CLAUDE.md` is the short form for Claude.

## Work with Claude

Claude runs in a container with its own GitHub identity, so it can open pull requests but cannot approve them, merge them without your approval, or change workflows. With Docker Desktop running, set it up once from PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Set-ClaudeIdentity.ps1
```

Then start Claude whenever you need it. The first time, sign in with your Claude plan.

```powershell
docker compose --file containers/claude/compose.yaml run --rm claude
```

The container has its own copy of the repository. Changes reach you only through pull requests.
