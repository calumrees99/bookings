# Coding standards

Version 0.1, 22 December 2026. For review by Calum.

These rules apply to all code in the factory, whether a person or Claude writes it. The first product is a tradesman's website, booking system and CRM. `CLAUDE.md` gives Claude the same rules in short form. If the two disagree, this file is right and `CLAUDE.md` needs fixing.

## Decisions behind these rules

| Decision | Status |
| --- | --- |
| C# for the application, Terraform for infrastructure | Confirmed by Calum |
| Public GitHub repository | Confirmed by Calum |
| .NET 10, the long-term support release, supported until 14 November 2028 | Guess |
| Blazor for web pages, so the site stays in one language | Guess |
| Entity Framework Core with Azure SQL, and SQL Server in a local container | Guess, shared with the factory design |
| The limits: 90% and 80% coverage, complexity 10, 60-line methods, 400-line pull requests | Guess, change after a month of use |

## How rules are enforced

- **Formatter**, **linter**, **test** and **scanner** rules run in GitHub Actions and block the merge when they fail. The compiler counts as a linter here, because every warning is an error.
- **Setting** means GitHub itself refuses the action.
- **Review** means a person must look. These rules are kept only because they are essential and no tool can judge them.
- PR-3 is the only rule that warns without blocking.

`scripts/check.sh` runs everything that works on a laptop. GitHub Actions should call the same script, so a local pass and a pipeline pass mean the same thing.

## Specifications

Every piece of work starts as a GitHub issue, made with the "Piece of work" form. That includes fixes and changes to the factory. Claude writes the acceptance criteria into the issue, and Calum reads it and adds the `spec-approved` label.

| ID | Rule | Enforced by |
| --- | --- | --- |
| SPC-1 | A pull request closes only open issues that Calum approved. Calum adds the label by hand, and editing the issue afterwards cancels the approval. | Test: `check-spec.sh` |
| SPC-2 | Each criterion is a table row with a number, a "Given, when, then" sentence, and Critical, High, Medium or Low for what happens if it fails. | Test: `check-spec.sh` |

The table is the one in the product specification:

```markdown
### Acceptance criteria

| No. | Given, when, then | If it fails |
| --- | --- | --- |
| S3.8 | Given a quote older than 24 hours, when the customer tries to book, then they are asked to recalculate and no booking is made | High |
```

Copy the number from the product specification and never reuse it. Work that is not in the product specification uses `I`, the issue number and a count, such as `I12.1`.

These rules block a merge once an admin has run `scripts/Enable-SpecApprovedCheck.ps1`. Three limits to know about:

- GitHub records whether an app added the label. A label that Claude adds with Calum's own GitHub CLI sign-in looks the same as one that Calum adds, so the rule is only firm once Claude has its own identity.
- The check cannot tell whether a pull request does only what its issue says. That is for review.
- When approval changes, the check runs again on open pull requests by itself. It takes about a minute, so do not merge in that time.

## Application code

| ID | Rule | Enforced by |
| --- | --- | --- |
| APP-1 | C# is formatted by the tool, never by hand. | Formatter: `dotnet format` with `.editorconfig` |
| APP-2 | No compiler warnings. Nullable reference types stay on. | Linter: compiler, `TreatWarningsAsErrors` |
| APP-3 | Await every task. No `async void`, no `.Result` or `.Wait()`. Pass the cancellation token on. | Linter: CS4014, MA0155, MA0042, CA2016 |
| APP-4 | A `switch` expression over an enum names every value. | Linter: CS8509 |
| APP-5 | A method has a complexity of 10 or less and at most 60 lines. | Linter: CA1502, MA0051 |
| APP-6 | `Domain` holds business rules and uses no packages or other projects. `Infrastructure` may use `Domain`. `Web` may use both. | Test: `LayerTests` |
| APP-7 | Get the time from an injected `TimeProvider`. Use `DateTimeOffset`, store UTC, and show times in Europe/London. | Linter: RS0030 for the clock. Test: bookings either side of a clock change |
| APP-8 | Money is a whole number of pence in the `Money` type. | Test: `MoneyTests` |
| APP-9 | No unused code and no TODO comments. Open an issue instead. | Linter: IDE0005, IDE0051, IDE0052, IDE0060, CA1812, MA0026 |
| APP-10 | Every suppressed check gives its reason on the same line. | Test: `SuppressionTests` |
| APP-11 | Settings come from a typed options class, not from environment variables read in code. | Linter: RS0030 |
| APP-12 | The database schema changes only through an Entity Framework migration. | Test: `MigrationTests` |
| APP-13 | A release never drops or renames a column that the previous release still uses. | Review |

## Naming

| ID | Rule | Enforced by |
| --- | --- | --- |
| NAM-1 | Types, methods and properties are `PascalCase`. Locals and parameters are `camelCase`. Private fields are `_camelCase`. Interfaces start with `I`. | Linter: IDE1006 |
| NAM-2 | One public type per file, and the file has the type's name. | Linter: MA0048 |
| NAM-3 | Terraform names are `snake_case`. | Linter: TFLint `terraform_naming_convention` |
| NAM-4 | Azure names are built once in `local.names`, as `type-product-environment-region`, such as `rg-bookings-dev-uks`. | Test: `InfrastructureTests` for the shared local. Review for the pattern |

## Testing

| ID | Rule | Enforced by |
| --- | --- | --- |
| TST-1 | Every acceptance criterion has at least one test that names its ID. | Review, until a test compares the numbers in SPC-2 with the tests |
| TST-2 | Unit tests cover 90% of branches in `Domain`. Integration tests cover 80% of lines in `Web` and `Infrastructure`. | Test: Coverlet thresholds |
| TST-3 | A bug fix includes a test that failed before the fix. | Review |
| TST-4 | Tests that need a database use SQL Server in a container, never an in-memory substitute. | Test: `LayerTests` |
| TST-5 | No skipped tests, and no fixed waits. | Test: `SuppressionTests`. Linter: RS0030 |
| TST-6 | Two people booking the same slot at the same moment: exactly one succeeds. | Test: integration |
| TST-7 | Public pages have no serious or critical accessibility faults. | Test: Playwright with axe |
| TST-8 | Never weaken a test, limit or check to make a build pass. | Review. `.github/CODEOWNERS` makes a change to a check's files wait for Calum. Test: `ProjectSettingsTests` fails when a project file under `src` or `tests` sets warnings, analysis, nullable checks or package audits |
| TST-9 | `tests/EndToEndTests` holds only whole journeys, such as getting a quote and sending a request, run in Chrome against the built image by `scripts/test-image.sh <image>`. Each journey invents its own details, so journeys run side by side. Anything smaller, such as one form's rules or one page's answer, goes in the faster integration tests. A new journey adds its test here. Nothing retries a failed test, and the run takes under 10 minutes. | Review for what belongs here. Test: `TestImageTests`, `LayerTests` |

## Security

| ID | Rule | Enforced by |
| --- | --- | --- |
| SEC-1 | No secrets in the repository or its history. | Scanner: Betterleaks. Setting: GitHub push protection |
| SEC-2 | Every page and endpoint needs sign-in, unless it is on the public list in `EndpointTests`. | Test: `EndpointTests` |
| SEC-3 | A signed-in person can reach only their own records. Each endpoint that takes a record ID has a test using someone else's ID. | Test: integration. Review that the test exists |
| SEC-4 | Database access uses LINQ or `FromSql`, never SQL built from strings. | Linter: RS0030. Scanner: CodeQL |
| SEC-5 | No raw HTML through `MarkupString`. | Linter: RS0030 |
| SEC-6 | Package versions are fixed and locked, with no known high or critical vulnerabilities, including indirect packages. | Scanner: NuGet audit, NU1903 and NU1904. Linter: locked restore |
| SEC-7 | Logs hold record IDs, never names, contact details, addresses or tokens. All logging uses `[LoggerMessage]` methods. | Linter: CA1848. Test: `LoggingTests` |
| SEC-8 | No open critical or high code scanning alerts. | Scanner: CodeQL. Setting: ruleset |
| SEC-9 | Responses carry security headers, forms check the anti-forgery token, and public forms are rate limited. | Test: integration |
| SEC-10 | No real customer data in the repository, issues or tests. The repository is public. | Review |

## Containers

| ID | Rule | Enforced by |
| --- | --- | --- |
| CON-1 | Base images are pinned by digest. | Test: `InfrastructureTests` |
| CON-2 | Containers do not run as root. | Scanner: Checkov CKV_DOCKER_3 |
| CON-3 | The built image has no fixable critical or high vulnerabilities. | Scanner: Trivy |
| CON-4 | One image runs on a laptop, in the pipeline and in Azure. Only settings differ. The image that passes the end-to-end tests is the one released. | Test: `scripts/test-image.sh` runs the end-to-end tests against the image the Image job built |

## Infrastructure as code

| ID | Rule | Enforced by |
| --- | --- | --- |
| IAC-1 | Terraform is formatted by the tool. | Formatter: `terraform fmt` |
| IAC-2 | Configuration is valid. Variables and outputs have a type and description, and nothing is unused. | Linter: `terraform validate`, TFLint with the `all` preset and the azurerm ruleset |
| IAC-3 | No failed security checks. | Scanner: Checkov |
| IAC-4 | Terraform never holds a secret. Use managed identity first, and a write-only (`_wo`) argument when a secret is unavoidable. | Test: `InfrastructureTests` |
| IAC-5 | Terraform and provider versions are pinned, and the lock file is committed. | Linter: TFLint, `init -lockfile=readonly` |
| IAC-6 | Only resource types in `infra/allowed-resource-types.txt` are used, which keeps costly services out. Adding one means stating its monthly cost. | Test: `InfrastructureTests`. Review for the cost |
| IAC-7 | Resources that hold data set `prevent_destroy`. | Linter: TFLint `azurerm_resources_missing_prevent_destroy` |
| IAC-8 | A person reads the plan before apply. Apply runs only from the pipeline. | Setting: GitHub environment with a required reviewer. Review |

## GitHub Actions

| ID | Rule | Enforced by |
| --- | --- | --- |
| GHA-1 | Actions are pinned to a full commit SHA, with the version in a comment. | Scanner: zizmor `unpinned-uses`. Setting: require SHA pinning |
| GHA-2 | Workflows start with `permissions: {}`, and each job asks for only what it needs. | Scanner: zizmor `excessive-permissions` |
| GHA-3 | Never put `${{ }}` values inside a `run` script. Pass them through `env`. | Scanner: zizmor `template-injection` |
| GHA-4 | Azure sign-in uses OpenID Connect, never a stored secret. | Test: `WorkflowTests` |
| GHA-5 | No `pull_request_target`. | Scanner: zizmor `dangerous-triggers` |
| GHA-6 | Every job sets `timeout-minutes`. | Test: `WorkflowTests` |
| GHA-7 | Checkout sets `persist-credentials: false`. | Scanner: zizmor `artipacked` |
| GHA-8 | Terraform plans and state are never uploaded as artifacts. The repository is public. | Test: `WorkflowTests` |
| GHA-9 | Workflow syntax and embedded shell are valid. | Linter: actionlint with ShellCheck |

## Pull requests

| ID | Rule | Enforced by |
| --- | --- | --- |
| PR-1 | The title follows Conventional Commits, such as `feat(booking): refuse overlapping slots`. | Linter: `check-pr.sh` |
| PR-2 | The description links an issue, such as `Closes #12`. | Linter: `check-pr.sh` |
| PR-3 | Aim for 400 changed lines or fewer, not counting lock files and migrations. | Linter: `check-pr.sh`, warns only |
| PR-4 | `main` changes only by squash-merged pull request, with every check passing. | Setting: ruleset |
| PR-5 | A pull request merges by itself once every check passes. A change to a guardrail also needs Calum's approval. Claude never approves, and never merges by hand. | Setting: ruleset with code owner review, and auto-merge. `.claude/settings.json` also denies Claude `gh pr merge` |
| PR-6 | The description says what changed, why, how it was tested, and why any new package is needed. | Review |
| PR-7 | Claude cannot change workflows or repository settings. | Setting: GitHub App permissions, checked by `prove-identity` |

### Who opens, approves and merges

- **Calum approves the work.** The `spec-approved` label on the issue is the one manual step for ordinary work.
- **Claude opens.** Claude works in the container in `containers/claude`, as its own private GitHub App. A second container holds the app's private key and gives Claude only a token that lasts an hour.
- **A worker starts the work.** A container looks for approved issues once a minute and runs Claude on them, one at a time. It leaves alone an issue that is assigned or already has a pull request, so assign an issue before building it any other way. If the specification has a line starting `**Build after** #41, #42.`, it waits until each of those issues is closed as completed, and starts later issues meanwhile. It gives Claude only the approved specification, never the title or comments. After three attempts it says why on the issue and stops. A second worker, `worker-2`, can run beside it on the same computer. Each has its own copy of the repository, takes a lock on an issue before it starts, and keeps it until it moves on, so two workers never build the same issue. They share the count of attempts. The `worker-1` or `worker-2` label shows who has an issue. It is only for people to read, and no worker decides anything from it.
- **GitHub merges.** Another container sets each pull request to merge by itself, and updates its branch when `main` moves on. It covers every pull request from a branch in this repository, including Calum's. A draft is left alone. If Docker Desktop is not running, new pull requests wait.
- **Calum approves guardrail changes.** `.github/CODEOWNERS` lists them: workflows, scripts, containers, the rule tests, Terraform, these standards, Claude's rules, the Claude Code settings in any folder (`.claude` and `.mcp.json`), and the settings of each analyzer and scanner. `GuardrailTests` checks that the list covers them. Claude does not ask before editing any of these, so this approval is the only check on them. An approval from Claude or any other app does not count. GitHub's extra approval for unattributed changes is off, because nobody else could give it.

Two cases need more than that:

- **A guardrail change opened under Calum's account cannot merge.** GitHub does not let an author approve their own work. This includes pull requests that a Claude project thread opens. Ask Claude in the container to open the pull request from the same branch.
- **A workflow change needs Calum to push it.** Claude opens the pull request, then Calum pushes the change to its branch, approves it and merges it. Claude's app may not touch workflows.

What this does not catch: Claude can still weaken an ordinary test, add a package, or suppress a rule with a reason, and that merges if the checks pass.

An admin turns this on with `scripts/Set-ClaudeIdentity.ps1`, after `scripts/Enable-SpecApprovedCheck.ps1`. Until then nothing merges by itself, and nothing needs approval. If a mistake here ever blocks every merge, run `scripts/Set-GitHubGuardrails.ps1 -OwnerApproval:$false`. To stop pull requests merging by themselves, use `-AutoMerge:$false`.

Do not open the container through an editor's dev container feature. Editors can pass the computer's own GitHub sign-in into it.

## What has been tested

A small sample project passes these checks. I then broke rules on purpose and confirmed that the checks failed.

- **Seen to fail as intended:** APP-2 to APP-6, APP-8, APP-10, APP-11, TST-4, NAM-1 to NAM-4, SEC-1, SEC-2, SEC-4 and SEC-5 (linter part), SEC-6, SEC-7, CON-1, CON-2, IAC-1 to IAC-4, IAC-6, IAC-7, GHA-1 to GHA-9, PR-1 to PR-3. Also the method length limit, the `Domain` coverage limit in TST-2, skipped tests and fixed waits in TST-5, the clock ban in APP-7, and the unused usings, unused members and TODO checks in APP-9.
- **Seen to work on GitHub, 22 December 2026:** the standards checks, Trivy and CodeQL passed on the first push, and CodeQL had no open alerts. GitHub refused a direct push to `main` (PR-4). Secret scanning, push protection and the setting that requires SHA pinning (GHA-1) read back as on.
- **Not tested yet:** Trivy, CodeQL, push protection and required SHA pinning have not been seen to block a deliberate fault. Playwright needs the real application. The integration tests cover one page and one table so far. The production environment (IAC-8) does not exist yet. The unused-parameter and unused-class checks in APP-9 and the version pins in IAC-5 are configured but were not triggered.
- **Seen to work on GitHub, 23 December 2026, Claude's identity:** GitHub refused a workflow change from `calumrees99-claude[bot]`, and refused to merge this line without Calum's approval (PR-5, PR-7).

Three limits to know about:

- `dotnet format` formats `.cs` files but not the markup in `.razor` files. The banned-symbol rules do cover code inside them.
- Checkov's rules for customer-managed keys and private endpoints are switched off in `.checkov.yaml`, because both cost money every month. Review that before a paying client goes live.
- The Terraform lock file in the starter project covers Linux only. On a Mac or Windows laptop, run `terraform -chdir=infra providers lock -platform=linux_amd64 -platform=darwin_arm64 -platform=windows_amd64` once and commit the result.

## Changing a rule

Change this file, the tool's configuration and `CLAUDE.md` in one pull request. A new rule needs an ID and an enforcement method. If nothing can check it and it is not essential, leave it out.

## Sources

- [.NET support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)
- [.NET code analysis](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/overview)
- [NuGet package auditing](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages)
- [Terraform write-only arguments](https://developer.hashicorp.com/terraform/language/manage-sensitive-data/write-only)
- [Terraform azurerm backend](https://developer.hashicorp.com/terraform/language/backend/azurerm)
- [GitHub Actions secure use](https://docs.github.com/en/actions/reference/security/secure-use)
- [GitHub rulesets](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets)
- [zizmor audits](https://docs.zizmor.sh/audits/)
- [Betterleaks](https://github.com/betterleaks/betterleaks)
- [How Claude Code reads CLAUDE.md](https://code.claude.com/docs/en/memory)
