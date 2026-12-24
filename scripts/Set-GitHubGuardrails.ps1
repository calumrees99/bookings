# Turns on the GitHub guardrails for a repository. Safe to run again: it updates what is already there.
#
# Needs the GitHub CLI (winget install --id GitHub.cli) and an account that is an admin of the repository.
# Usage: powershell -ExecutionPolicy Bypass -File .\scripts\Set-GitHubGuardrails.ps1
#
# -OwnerApproval makes a code owner's approval required on changes to the files in .github/CODEOWNERS.
# -AutoMerge lets pull requests merge by themselves once every rule is met, and deletes their branches afterwards.
# Set-ClaudeIdentity.ps1 uses both, once it has proved that they are safe. Leaving one out keeps the current choice,
# except that auto-merge is never left on without owner approval.
# To turn one off, for example if nothing can be merged, use a PowerShell window:
# .\scripts\Set-GitHubGuardrails.ps1 -OwnerApproval:$false

param(
    [string]$Repository = 'calumrees99/bookings',
    [switch]$OwnerApproval,
    [switch]$AutoMerge
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
# Windows PowerShell can add a byte order mark to piped text, which GitHub rejects as invalid JSON.
[Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false

$ruleset = @'
{
  "name": "Protect main",
  "target": "branch",
  "enforcement": "active",
  "bypass_actors": [],
  "conditions": { "ref_name": { "include": ["~DEFAULT_BRANCH"], "exclude": [] } },
  "rules": [
    { "type": "deletion" },
    { "type": "non_fast_forward" },
    { "type": "required_linear_history" },
    {
      "type": "pull_request",
      "parameters": {
        "required_approving_review_count": 0,
        "dismiss_stale_reviews_on_push": true,
        "require_code_owner_review": false,
        "require_last_push_approval": false,
        "require_extra_approval_for_unattributed_changes": false,
        "required_review_thread_resolution": true,
        "allowed_merge_methods": ["squash"]
      }
    },
    {
      "type": "required_status_checks",
      "parameters": {
        "strict_required_status_checks_policy": true,
        "do_not_enforce_on_create": false,
        "required_status_checks": [
          { "context": "Description", "integration_id": 15368 },
          { "context": "Standards", "integration_id": 15368 },
          { "context": "Image", "integration_id": 15368 },
          { "context": "CodeQL (csharp)", "integration_id": 15368 },
          { "context": "CodeQL (actions)", "integration_id": 15368 }
        ]
      }
    },
    {
      "type": "code_scanning",
      "parameters": {
        "code_scanning_tools": [
          { "tool": "CodeQL", "security_alerts_threshold": "high_or_higher", "alerts_threshold": "errors" }
        ]
      }
    }
  ]
}
'@

# Calls the GitHub API and returns the parsed reply. Stops the script if GitHub refuses.
# Keep request bodies in plain ASCII, because Windows PowerShell changes other characters in a pipe.
function Invoke-GitHub {
    param([string]$Method, [string]$Path, [string]$Body)

    $arguments = @('api', '--hostname', 'github.com', '--method', $Method, $Path)
    if ($Body) {
        $reply = $Body | & gh @arguments --input -
    }
    else {
        $reply = & gh @arguments
    }
    if ($LASTEXITCODE -ne 0) {
        throw "GitHub refused $Method $Path. $reply"
    }
    if ($reply) { ($reply -join "`n") | ConvertFrom-Json }
}

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw 'The GitHub CLI is not installed. Run: winget install --id GitHub.cli   Then open a new window and run this script again.'
}
& gh auth token --hostname github.com | Out-Null
if ($LASTEXITCODE -ne 0) {
    & gh auth login --hostname github.com --web --git-protocol https
    if ($LASTEXITCODE -ne 0) { throw 'GitHub sign-in did not finish.' }
}

$repo = Invoke-GitHub GET "repos/$Repository"
if (-not $repo.permissions.admin) { throw "This GitHub account is not an admin of $Repository." }

# 1. Require actions to be pinned to a full commit SHA, and keep the other Actions settings as they are.
$actions = Invoke-GitHub GET "repos/$Repository/actions/permissions"
$body = @{ enabled = $actions.enabled; sha_pinning_required = $true }
if ($actions.enabled) { $body.allowed_actions = $actions.allowed_actions }
Invoke-GitHub PUT "repos/$Repository/actions/permissions" ($body | ConvertTo-Json) | Out-Null

# 2. Protect main.
$wanted = $ruleset | ConvertFrom-Json
$approval = $OwnerApproval.IsPresent
# Assigning first unrolls the list, which Windows PowerShell otherwise passes on as one object.
$rulesets = Invoke-GitHub GET "repos/$Repository/rulesets?includes_parents=false&per_page=100"
$existing = @($rulesets | Where-Object { $_.name -eq $wanted.name })
if ($existing.Count -gt 0) {
    $current = Invoke-GitHub GET "repos/$Repository/rulesets/$($existing[0].id)"
    if (-not $PSBoundParameters.ContainsKey('OwnerApproval')) {
        $rule = $current.rules | Where-Object { $_.type -eq 'pull_request' }
        $approval = [bool]($rule -and $rule.parameters.require_code_owner_review)
    }

    # Keep required checks that something else added, because saving replaces the whole ruleset.
    $listed = ($wanted.rules | Where-Object { $_.type -eq 'required_status_checks' }).parameters.required_status_checks
    $live = $current.rules | Where-Object { $_.type -eq 'required_status_checks' }
    if ($live) {
        $last = '{ "context": "CodeQL (actions)", "integration_id": 15368 }'
        foreach ($check in $live.parameters.required_status_checks) {
            if ($listed.context -contains $check.context) { continue }
            $ruleset = $ruleset.Replace($last, "$last, $($check | ConvertTo-Json -Compress)")
            Write-Host "      Keeping the extra required check '$($check.context)'"
        }
    }
}
if ($approval) {
    # Without this file on main, or with a mistake in it, GitHub would ask nobody.
    Invoke-GitHub GET "repos/$Repository/contents/.github/CODEOWNERS" | Out-Null
    $mistakes = (Invoke-GitHub GET "repos/$Repository/codeowners/errors").errors
    if ($mistakes) { throw "GitHub found a mistake in .github/CODEOWNERS. $($mistakes[0].message)" }
    $ruleset = $ruleset.Replace('"require_code_owner_review": false', '"require_code_owner_review": true')
}
if ($existing.Count -gt 0) {
    $saved = Invoke-GitHub PUT "repos/$Repository/rulesets/$($existing[0].id)" $ruleset
}
else {
    $saved = Invoke-GitHub POST "repos/$Repository/rulesets" $ruleset
}

# 3. Label how serious a fault is. scripts/check-bugs.sh blocks releases while a critical or high fault is open.
$severityLabels = @(
    @{ name = 'critical'; color = 'b60205'; description = 'Danger to people, exposed personal data, a lost, doubled or wrong visit, or the site down' }
    @{ name = 'high'; color = 'd93f0b'; description = 'A main journey fails or gives a wrong price, time or message' }
    @{ name = 'medium'; color = 'fbca04'; description = 'Something else fails or looks wrong, but every main journey works' }
    @{ name = 'low'; color = 'c5def5'; description = 'A small blemish, such as a typo' }
)
foreach ($label in $severityLabels) {
    $path = "repos/$Repository/labels/$($label.name)"
    & gh api --hostname github.com $path 2>$null | Out-Null
    if ($LASTEXITCODE -eq 0) { Invoke-GitHub PATCH $path ($label | ConvertTo-Json) | Out-Null }
    else { Invoke-GitHub POST "repos/$Repository/labels" ($label | ConvertTo-Json) | Out-Null }
}

# 4. Read everything back from GitHub.
$failed = $false
function Write-Result {
    param([bool]$Passed, [string]$Text)
    if ($Passed) { Write-Host "OK    $Text" -ForegroundColor Green }
    else { Write-Host "FAIL  $Text" -ForegroundColor Red; $script:failed = $true }
}

$actions = Invoke-GitHub GET "repos/$Repository/actions/permissions"
Write-Result $actions.sha_pinning_required 'Actions must be pinned to a full commit SHA'

$saved = Invoke-GitHub GET "repos/$Repository/rulesets/$($saved.id)"
$types = @($saved.rules | ForEach-Object { $_.type })
$missing = @($wanted.rules | ForEach-Object { $_.type } | Where-Object { $types -notcontains $_ })
Write-Result ($saved.enforcement -eq 'active' -and $missing.Count -eq 0) "Ruleset '$($wanted.name)' is active with every rule"
$rule = $saved.rules | Where-Object { $_.type -eq 'pull_request' }
$protected = $rule.parameters.require_code_owner_review
if ($approval) { Write-Result $protected "Guardrail changes need a code owner's approval" }
else { Write-Host '      Guardrail changes need no approval' }

$absent = @($severityLabels | Where-Object {
        & gh api --hostname github.com "repos/$Repository/labels/$($_.name)" 2>$null | Out-Null
        $LASTEXITCODE -ne 0
    })
Write-Result ($absent.Count -eq 0) 'The fault labels critical, high, medium and low exist'

$security = $repo.security_and_analysis
Write-Result ($security.secret_scanning.status -eq 'enabled') 'Secret scanning is on'
Write-Result ($security.secret_scanning_push_protection.status -eq 'enabled') 'Push protection is on'

$reply = Invoke-GitHub GET "repos/$Repository/code-scanning/alerts?state=open&tool_name=CodeQL&per_page=100"
$alerts = @($reply | Where-Object { $_ })
Write-Result ($alerts.Count -eq 0) "CodeQL has no open alerts (found $($alerts.Count))"
$alerts | ForEach-Object { Write-Host "      $($_.rule.description): $($_.html_url)" }

# 5. Allow auto-merge last, and only if the rules that replace a person's approval are really on.
# Turning owner approval off turns auto-merge off too. Otherwise guardrail changes would merge unseen.
if ($PSBoundParameters.ContainsKey('AutoMerge') -or -not $approval) {
    if ($AutoMerge) {
        $checks = ($saved.rules | Where-Object { $_.type -eq 'required_status_checks' }).parameters.required_status_checks
        if ($checks.context -notcontains 'Spec approved') {
            throw 'Auto-merge stays off, because main does not require an approved specification. Run Enable-SpecApprovedCheck.ps1 first.'
        }
        if ($failed -or -not $protected) { throw 'Auto-merge stays off, because the guardrails above are not all on.' }
    }
    $body = @{ allow_auto_merge = $AutoMerge.IsPresent; delete_branch_on_merge = $true } | ConvertTo-Json
    $repo = Invoke-GitHub PATCH "repos/$Repository" $body
    Write-Result ($repo.allow_auto_merge -eq $AutoMerge.IsPresent) "Auto-merge is set to $($AutoMerge.IsPresent)"
}

if ($failed) { exit 1 }
$global:LASTEXITCODE = 0
Write-Host "Done. The guardrails are on for $Repository."
