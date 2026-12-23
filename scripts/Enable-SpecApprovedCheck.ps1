# Adds the "Spec approved" check to a repository, proves that it works, then makes it required on main.
# Safe to run again: it carries on from where it stopped.
#
# Run it after scripts/check-spec.sh is on main. It opens a pull request that adds the workflow, because Claude
# may not push workflow files. It then waits while you approve that work and merge it in the browser.
# Needs the GitHub CLI (winget install --id GitHub.cli) and an account that is an admin of the repository.
# Usage: powershell -ExecutionPolicy Bypass -File .\Enable-SpecApprovedCheck.ps1

param(
    [string]$Repository = 'calumrees99/bookings'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
# Windows PowerShell can add a byte order mark to piped text, which GitHub rejects as invalid JSON.
[Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false

$check = 'Spec approved'
$label = 'spec-approved'
$branch = 'ci/spec-approved'
$path = '.github/workflows/spec-approved.yml'

$workflow = @'
name: Spec approved

on:
  pull_request:
    types: [opened, edited, synchronize, reopened]
  issues:
    types: [labeled, unlabeled, edited, closed, reopened]

permissions: {}

concurrency:
  group: spec-approved-${{ github.event.pull_request.number || github.event.issue.number }}
  cancel-in-progress: true

jobs:
  spec:
    name: Spec approved
    if: github.event_name == 'pull_request'
    runs-on: ubuntu-24.04
    timeout-minutes: 5
    permissions:
      contents: read
      issues: read
    steps:
      # The script comes from main, so a pull request cannot change the check that judges it.
      - uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7.0.1
        with:
          ref: ${{ github.event.pull_request.base.ref }}
          persist-credentials: false
      - name: Check the linked issue
        env:
          PR_BODY: ${{ github.event.pull_request.body }}
          APPROVER: ${{ github.repository_owner }}
          GH_REPO: ${{ github.repository }}
          GH_TOKEN: ${{ github.token }}
        run: scripts/check-spec.sh

  recheck:
    name: Check open pull requests again
    if: github.event_name == 'issues'
    runs-on: ubuntu-24.04
    timeout-minutes: 10
    permissions:
      actions: write
      contents: read
      pull-requests: read
    steps:
      - uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7.0.1
        with:
          persist-credentials: false
      - name: Run the check again
        env:
          ISSUE: ${{ github.event.issue.number }}
          GH_REPO: ${{ github.repository }}
          GH_TOKEN: ${{ github.token }}
        run: scripts/recheck-spec.sh
'@

$specification = @'
### Kind of work

Factory or housekeeping

### What is needed, and why

The script that checks for an approved specification is on main, but no workflow runs it yet. Add the workflow.

### Acceptance criteria

| No. | Given, when, then | If it fails |
| --- | --- | --- |
| I{0}.1 | Given this issue is not approved, when the pull request opens, then "Spec approved" fails | High |
| I{0}.2 | Given the owner approves this issue by hand, when the check runs again, then "Spec approved" passes | High |
'@

# Calls the GitHub API and returns the parsed reply. Stops the script if GitHub refuses.
# Keep request bodies in plain ASCII, because Windows PowerShell changes other characters in a pipe.
function Invoke-GitHub {
    param([string]$Method, [string]$Path, $Body)

    $arguments = @('api', '--hostname', 'github.com', '--method', $Method, "repos/$Repository$Path")
    if ($Body) {
        $reply = ConvertTo-Json $Body -Depth 20 | & gh @arguments --input -
    }
    else {
        $reply = & gh @arguments
    }
    if ($LASTEXITCODE -ne 0) {
        throw "GitHub refused $Method $Path. $reply"
    }
    if ($reply) { ($reply -join "`n") | ConvertFrom-Json }
}

# Asks again every 10 seconds until the script block returns something.
function Wait-For {
    param([string]$What, [int]$Minutes, [scriptblock]$Test)

    Write-Host "Waiting for $What..."
    $deadline = (Get-Date).AddMinutes($Minutes)
    while ((Get-Date) -lt $deadline) {
        $found = & $Test
        if ($found) { return $found }
        Start-Sleep -Seconds 10
    }
    throw "Stopped after $Minutes minutes without $What. Run this script again to carry on."
}

function Test-OnMain {
    param([string]$Folder, [string]$Name)
    $files = Invoke-GitHub GET "/contents/${Folder}?ref=main"
    return @($files | Where-Object { $_.name -eq $Name }).Count -gt 0
}

function Wait-ForResult {
    param([string]$Commit, [string]$Wanted)
    Wait-For "'$check' to report $Wanted" 5 {
        $runs = Invoke-GitHub GET "/commits/$Commit/check-runs?check_name=Spec%20approved&filter=latest"
        $runs.check_runs | Where-Object { $_.conclusion -eq $Wanted } | Select-Object -First 1
    }
}

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw 'The GitHub CLI is not installed. Run: winget install --id GitHub.cli   Then open a new window and run this script again.'
}
& gh auth token --hostname github.com | Out-Null
if ($LASTEXITCODE -ne 0) {
    & gh auth login --hostname github.com --web --git-protocol https --scopes workflow
    if ($LASTEXITCODE -ne 0) { throw 'GitHub sign-in did not finish.' }
}
if (-not (& gh api --hostname github.com --include user | Select-String -Pattern '^X-Oauth-Scopes:.*\bworkflow\b')) {
    Write-Host 'GitHub needs your permission to add a workflow file.'
    & gh auth refresh --hostname github.com --scopes workflow
    if ($LASTEXITCODE -ne 0) { throw 'GitHub sign-in did not finish.' }
}
if (-not (Invoke-GitHub GET '').permissions.admin) { throw "This GitHub account is not an admin of $Repository." }
if (-not (Test-OnMain 'scripts' 'check-spec.sh')) { throw 'scripts/check-spec.sh is not on main yet. Merge that pull request first.' }

$rulesets = Invoke-GitHub GET '/rulesets?includes_parents=false&per_page=100'
$protection = @($rulesets | Where-Object { $_.name -eq 'Protect main' })
if ($protection.Count -ne 1) { throw "There is no 'Protect main' ruleset. Run Set-GitHubGuardrails.ps1 first." }
$rules = (Invoke-GitHub GET "/rulesets/$($protection[0].id)").rules

# 1. Create the label.
$labels = Invoke-GitHub GET '/labels?per_page=100'
if (-not ($labels | Where-Object { $_.name -eq $label })) {
    Invoke-GitHub POST '/labels' @{ name = $label; color = '0e8a16'; description = 'The owner has read and approved this specification' } | Out-Null
}

# 2. Add the workflow through a pull request, which is also the first real test of the check.
if (-not (Test-OnMain '.github/workflows' 'spec-approved.yml')) {
    $owner = $Repository.Split('/')[0]
    $pull = Invoke-GitHub GET "/pulls?state=open&head=${owner}:$branch" | Select-Object -First 1
    if (-not $pull) {
        $approvals = ($rules | Where-Object { $_.type -eq 'pull_request' }).parameters.required_approving_review_count
        if ($approvals -gt 0) {
            throw "main already needs an approval, and you cannot approve your own pull request. Set required_approving_review_count to 0 in the 'Protect main' ruleset, run this script, then set it back."
        }

        $old = Invoke-GitHub GET "/git/matching-refs/heads/$branch"
        if ($old) { throw "The branch $branch is left over from an earlier try. Delete it on GitHub, then run this script again." }

        $main = Invoke-GitHub GET '/git/ref/heads/main'
        Invoke-GitHub POST '/git/refs' @{ ref = "refs/heads/$branch"; sha = $main.object.sha } | Out-Null
        $content = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($workflow.Replace("`r`n", "`n") + "`n"))
        Invoke-GitHub PUT "/contents/$path" @{ message = 'ci: require an approved specification'; branch = $branch; content = $content } | Out-Null

        $issue = Invoke-GitHub POST '/issues' @{ title = 'Run the approved specification check'; body = $specification }
        $body = $specification.Replace('{0}', $issue.number)
        Invoke-GitHub PATCH "/issues/$($issue.number)" @{ body = $body } | Out-Null
        $pull = Invoke-GitHub POST '/pulls' @{
            title = 'ci: require an approved specification'
            head  = $branch
            base  = 'main'
            body  = "Closes #$($issue.number)`n`nAdds the workflow that runs ``scripts/check-spec.sh``. Opened by ``scripts/Enable-SpecApprovedCheck.ps1``, which checks that it fails before the issue is approved and passes afterwards."
        }
    }
    $number = [regex]::Match($pull.body, 'Closes #(\d+)').Groups[1].Value
    $commit = $pull.head.sha

    $current = Invoke-GitHub GET "/issues/$number"
    if (-not ($current.labels | Where-Object { $_.name -eq $label })) {
        Wait-ForResult $commit 'failure' | Out-Null
        Write-Host "OK    '$check' refuses work without approval" -ForegroundColor Green
        Write-Host "Read this issue and add the $label label: $($current.html_url)"
        Start-Process $current.html_url
        Wait-For "the $label label" 30 {
            (Invoke-GitHub GET "/issues/$number").labels | Where-Object { $_.name -eq $label }
        } | Out-Null
    }
    # The part of the workflow that runs the check again by itself starts working once it is on main.
    $runs = Invoke-GitHub GET "/commits/$commit/check-runs?check_name=Spec%20approved&filter=latest"
    $refused = $runs.check_runs | Where-Object { $_.conclusion -eq 'failure' } | Select-Object -First 1
    if ($refused) {
        $run = [regex]::Match($refused.details_url, '/runs/(\d+)').Groups[1].Value
        Invoke-GitHub POST "/actions/runs/$run/rerun" | Out-Null
    }
    Wait-ForResult $commit 'success' | Out-Null
    Write-Host "OK    '$check' accepts approved work" -ForegroundColor Green

    Write-Host "Read this pull request and merge it when its checks pass: $($pull.html_url)"
    Start-Process $pull.html_url
    Wait-For 'the merge' 60 { (Invoke-GitHub GET "/pulls/$($pull.number)").merged } | Out-Null
}

# 3. Require the check. Everything else in the ruleset stays as it is.
$required = ($rules | Where-Object { $_.type -eq 'required_status_checks' }).parameters
if (-not ($required.required_status_checks | Where-Object { $_.context -eq $check })) {
    $required.required_status_checks = @($required.required_status_checks) + [pscustomobject]@{ context = $check; integration_id = 15368 }
    Invoke-GitHub PUT "/rulesets/$($protection[0].id)" @{ rules = @($rules) } | Out-Null
}

# 4. Read it back from GitHub.
$rules = (Invoke-GitHub GET "/rulesets/$($protection[0].id)").rules
$required = ($rules | Where-Object { $_.type -eq 'required_status_checks' }).parameters
if (-not ($required.required_status_checks | Where-Object { $_.context -eq $check })) { throw "GitHub did not save '$check' as a required check." }
Write-Host "OK    main requires '$check'" -ForegroundColor Green
Write-Host 'Done. Open pull requests need their branch updated, and an approved issue, before they can merge.'
