# Bookings

A website, booking system and CRM for a tradesman. This is a proof of concept with no real customers, and must never hold real customer data.

C# on .NET 10 with Blazor, SQL Server, and Terraform for Azure. So far it has a plain home page and the first slice of the case studies: a list and a page for each one. Quotes, booking and the CRM are not built yet.

## Run it

You need Docker Desktop, or Docker Engine 26 or later with Docker Compose. SQL Server uses about 2 GB of memory.

```bash
docker compose up --build
```

Open <http://localhost:8080>. The page shows "Example Electrical", which comes from the `BusinessSettings` table. "See our past work" leads to two invented case studies, which are added only when there are none. If port 8080 is taken, set `WEB_PORT` to another one.

- Stop it with Ctrl+C. The data is kept.
- Delete the data and start again: `docker compose down --volumes`
- The database password is random, made on the first start and kept beside the data. No password is in this repository.

## Create the account

The product has exactly one account, with a password and an authenticator code. Whoever hosts it creates the account once, with the app's database running:

```bash
docker compose run --rm migrate create-account
```

It asks for an email address, then a password twice, without showing it. The password is 12 to 128 characters, and a common one is refused. It then shows a key, and an `otpauth://` address of the same key, to add to an authenticator app, and ten recovery codes to keep somewhere safe. They are shown only once. Nothing is saved until you type a code from the app.

- If an account already exists, the command changes nothing and says so.
- To replace the account, run `docker compose run --rm migrate replace-account` and type `replace`.
- Every value is typed in, never put on the command line, where other programs can read it. None of them is logged.
- The password and recovery codes are kept only as salted hashes, and the key is encrypted with the app's data protection keys.

## Change the database

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/Web
```

Docker Compose applies new migrations before it starts the app.

## Check your change

On Linux x64 with the .NET 10 SDK, Docker and pipx:

```bash
scripts/install-tools.sh ~/.local/bin
tflint --chdir=infra --config="$PWD/.tflint.hcl" --init
scripts/check.sh
```

GitHub Actions runs the same script on every pull request, then scans the container image and runs CodeQL.

The rules are in [docs/coding-standards.md](docs/coding-standards.md). `CLAUDE.md` is the short form for Claude.

## Work with Claude

Claude runs in a container with its own GitHub identity. Its pull requests merge by themselves once every check passes, but only for issues you have approved. Changes to the guardrails, listed in `.github/CODEOWNERS`, also wait for your approval.

Run `scripts/Enable-SpecApprovedCheck.ps1` first. Then, with Docker Desktop running, set Claude up once from PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Set-ClaudeIdentity.ps1
```

Then start Claude whenever you need it. The first time, sign in with your Claude plan.

```powershell
docker compose --file containers/claude/compose.yaml run --rm claude
```

To have Claude build approved issues without being asked, sign in as above, then start the worker. It runs whenever Docker Desktop does.

```powershell
docker compose --file containers/claude/compose.yaml up --build --detach worker
```

It builds one issue at a time, oldest first. To keep an issue for yourself, assign it to someone. The worker uses your Claude plan and waits when the plan reaches a limit. Keep usage credits off in your Claude settings, or it could spend them.

- See what it is doing: `docker compose --file containers/claude/compose.yaml logs --follow worker`
- Stop it: `docker compose --file containers/claude/compose.yaml stop worker`

To build two issues at once, start the second worker by name. Like the first, it runs whenever Docker Desktop does until you stop it with `stop worker-2`.

```powershell
docker compose --file containers/claude/compose.yaml up --build --detach worker-2
```

The two workers never take the same issue, and three attempts means three in total. An issue being built carries the label `worker-1` or `worker-2`. The label is only there for you to read, so removing or adding it changes nothing.

The container has its own copy of the repository. Changes reach you only through pull requests. Pull requests are kept up to date and set to merge while Docker Desktop is running.
