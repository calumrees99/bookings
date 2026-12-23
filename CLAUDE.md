# Bookings

A website, booking system and CRM for a tradesman. C# on .NET 10 with Blazor, Entity Framework Core and SQL Server. Terraform for Azure. The GitHub repository is public.

<!-- Short form of docs/coding-standards.md. Change both in the same pull request. -->

## Commands

- Check everything: `scripts/check.sh`. It needs Docker. Run it before every commit and fix what fails. Your own container has no Docker, so there run each command in it except the integration tests, and read their result on the pull request.
- Run the app: `docker compose up --build`, then open http://localhost:8080.
- Add a migration: `dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/Web`, after `dotnet tool restore`.
- Fix formatting: `dotnet format` and `terraform fmt -recursive infra`
- Build: `dotnet build`
- Run one test project: `dotnet test --project tests/UnitTests`
- Test a built image end to end: `scripts/test-image.sh <image>`. It needs Docker and Chrome, and never builds.
- After changing a package version: `dotnet restore --force-evaluate`, then commit the lock files.

## Layout

- `src/Domain`: business rules. No packages and no references to other projects.
- `src/Infrastructure`: database, email and other outside services. May use `Domain`.
- `src/Web`: pages, endpoints and startup. May use both.
- `tests/UnitTests`: `Domain` only. `tests/IntegrationTests`: `Web` and `Infrastructure` with real SQL Server. `tests/EndToEndTests`: Playwright, given only the address of a running image. `tests/ArchitectureTests`: rules about the repository itself.
- `infra`: Terraform.
- `containers/claude`: the container you run in, with your own GitHub identity, and the worker that builds approved issues.

## C#

- Zero warnings. Nullable stays on.
- Await every task. No `async void`, `.Result` or `.Wait()`. Pass the `CancellationToken` on.
- Name every enum value in a `switch` expression. Do not add a catch-all arm.
- Keep methods to a complexity of 10 and 60 lines.
- Get the time from an injected `TimeProvider`. Use `DateTimeOffset`, store UTC, show Europe/London.
- Money is whole pence in the `Money` type.
- Read settings through a typed options class.
- Delete unused code. No TODO comments: mention the follow-up in the pull request.
- Change the schema only with an EF migration. Never drop or rename a column the previous release uses.
- `PascalCase` for types and members, `camelCase` for locals and parameters, `_camelCase` for private fields. One type per file, named after the type.

## Tests

- Every acceptance criterion has a test that names its ID.
- For a bug, write the failing test first.
- Add an end-to-end test only for a whole journey a customer takes. Everything smaller goes in the faster integration tests.
- Cover 90% of branches in `Domain` and 80% of lines in `Web` and `Infrastructure`.
- Use SQL Server in a container. Never use an in-memory database.
- No skipped tests and no fixed waits.
- When a check fails, fix the code. Never weaken a test, limit or check to pass. If the check looks wrong, stop and say so.

## Security

- Never write a secret, real customer data or a real person's details anywhere in the repository.
- Pages and endpoints need sign-in by default. To make one public, add it to the list in `EndpointTests` and say so in the pull request.
- An endpoint that takes a record ID checks that the caller owns the record, and has a test using someone else's ID.
- Query with LINQ or `FromSql`. Never build SQL from strings.
- No `MarkupString`.
- Public forms have anti-forgery checks and rate limits.
- Log through `[LoggerMessage]` methods. Log record IDs, never names, contact details, addresses or tokens.
- If you add a package, say why in the pull request.

## Containers and Terraform

- Pin base images by digest. Do not run as root.
- The same image runs everywhere. Only settings differ.
- Build Azure names in `local.names`, as `type-product-environment-region`.
- Give every variable and output a type or value and a description.
- No secrets in Terraform. Use managed identity, or a `_wo` argument if there is no other way.
- Use only types in `infra/allowed-resource-types.txt`. Ask before adding one, and give its monthly cost.
- Set `prevent_destroy` on anything that holds data.
- Never run `terraform apply` or `destroy`. The pipeline applies after a person reads the plan.

## GitHub Actions

- You cannot push changes to `.github/workflows`. Propose the change in the pull request description for a person to push.
- Pin actions to a full commit SHA with the version in a comment.
- Start with `permissions: {}` and grant per job. Set `timeout-minutes` on every job.
- Set `persist-credentials: false` on checkout.
- Pass `${{ }}` values through `env`, never inside `run`.
- Sign in to Azure with OpenID Connect. No `pull_request_target`.
- Never upload Terraform plans or state.

## Specifications

- Start only from an open issue with the `spec-approved` label. Never add that label, and do not edit the issue after it is approved.
- Before you build an issue, assign it to the repository owner. The worker in `containers/claude` builds every approved issue that nobody is assigned to. If the worker started you, leave the issue alone.
- Write criteria as `| S3.8 | Given ..., when ..., then ... | High |` under `### Acceptance criteria`. Copy the number from the product specification, or use `I12.1` for issue 12 if the work is not in it.
- The last column is Critical, High, Medium or Low.

## Pull requests

- One change per pull request, aiming for 400 changed lines or fewer.
- Title: `feat(booking): refuse overlapping slots`. Types: feat, fix, refactor, test, docs, build, ci, chore.
- The description says what changed, why and how it was tested, and includes `Closes #12`.
- A suppressed check gives its reason on the same line.
- A pull request merges by itself once its checks pass. Open it as a draft if it is not ready to merge.
- Files in `.github/CODEOWNERS` are guardrails, and changing one waits for the owner's approval. Keep such changes in their own pull request.
- Never approve, merge, force-push or push to `main`.
