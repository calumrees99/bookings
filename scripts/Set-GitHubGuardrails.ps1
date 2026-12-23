# Turns on the GitHub guardrails for a repository. Safe to run again: it updates what is already there.
#
# Needs the GitHub CLI (winget install --id GitHub.cli) and an account that is an admin of the repository.
# Usage: powershell -ExecutionPolicy Bypass -File .\scripts\Set-GitHubGuardrails.ps1
#
# -RequireApproval makes a code owner's approval required. Set-ClaudeIdentity.ps1 uses it once Claude can open
# pull requests as itself. Leaving it out keeps the current choice. If nothing can be merged, turn it off from
# a PowerShell window with: .\scripts\Set-GitHubGuardrails.ps1 -RequireApproval:$false

param(
    [string]$Repository = 'calumrees99/bookings',
    [switch]$RequireApproval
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
$approval = $RequireApproval.IsPresent
# Assigning first unrolls the list, which Windows PowerShell otherwise passes on as one object.
$rulesets = Invoke-GitHub GET "repos/$Repository/rulesets?includes_parents=false&per_page=100"
$existing = @($rulesets | Where-Object { $_.name -eq $wanted.name })
if ($existing.Count -gt 0) {
    $current = Invoke-GitHub GET "repos/$Repository/rulesets/$($existing[0].id)"
    if (-not $PSBoundParameters.ContainsKey('RequireApproval')) {
        $rule = $current.rules | Where-Object { $_.type -eq 'pull_request' }
        $approval = [bool]($rule -and $rule.parameters.required_approving_review_count -gt 0)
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
    # Without this file on main, any account that can write could give the approval, including Claude's.
    Invoke-GitHub GET "repos/$Repository/contents/.github/CODEOWNERS" | Out-Null
    $ruleset = $ruleset.Replace('"required_approving_review_count": 0', '"required_approving_review_count": 1')
    $ruleset = $ruleset.Replace('"require_code_owner_review": false', '"require_code_owner_review": true')
}
if ($existing.Count -gt 0) {
    $saved = Invoke-GitHub PUT "repos/$Repository/rulesets/$($existing[0].id)" $ruleset
}
else {
    $saved = Invoke-GitHub POST "repos/$Repository/rulesets" $ruleset
}

# 3. Read everything back from GitHub.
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
$required = $rule.parameters.required_approving_review_count -eq 1 -and $rule.parameters.require_code_owner_review
if ($approval) { Write-Result $required "A code owner's approval is required to merge" }
else { Write-Host '      No approval is required to merge' }

$security = $repo.security_and_analysis
Write-Result ($security.secret_scanning.status -eq 'enabled') 'Secret scanning is on'
Write-Result ($security.secret_scanning_push_protection.status -eq 'enabled') 'Push protection is on'

$reply = Invoke-GitHub GET "repos/$Repository/code-scanning/alerts?state=open&tool_name=CodeQL&per_page=100"
$alerts = @($reply | Where-Object { $_ })
Write-Result ($alerts.Count -eq 0) "CodeQL has no open alerts (found $($alerts.Count))"
$alerts | ForEach-Object { Write-Host "      $($_.rule.description): $($_.html_url)" }

if ($failed) { exit 1 }
$global:LASTEXITCODE = 0
Write-Host "Done. The guardrails are on for $Repository."
