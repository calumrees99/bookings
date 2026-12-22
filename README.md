# Bookings

A website, booking system and CRM for a tradesman. This is a proof of concept with no real customers, and must never hold real customer data.

C# on .NET 10 with Blazor, SQL Server, and Terraform for Azure. So far it is a walking skeleton: one page that reads one database table. The features are not built yet.

## Run it

You need Docker Desktop, or Docker Engine 26 or later with Docker Compose. SQL Server uses about 2 GB of memory.

```bash
docker compose up --build
```

Open <http://localhost:8080>. The page shows "Example Electrical", which comes from the `BusinessSettings` table. If port 8080 is taken, set `WEB_PORT` to another one.

- Stop it with Ctrl+C. The data is kept.
- Delete the data and start again: `docker compose down --volumes`
- The database password is random, made on the first start and kept beside the data. No password is in this repository.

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
