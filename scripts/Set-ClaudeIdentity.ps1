# Gives Claude its own GitHub identity, then lets pull requests merge by themselves once their checks pass.
# Changes to the files in .github/CODEOWNERS still need your approval. It proves both before it finishes.
# Safe to run again: it carries on from where it stopped.
#
# Run Enable-SpecApprovedCheck.ps1 first. Needs Docker Desktop running, and the GitHub CLI signed in as an admin of the repository.
# Your browser opens twice: once to create the GitHub App, once to install it on the repository.
# The app's private key goes straight into a Docker volume. It is never shown or saved anywhere else.
# Usage: powershell -ExecutionPolicy Bypass -File .\scripts\Set-ClaudeIdentity.ps1

param(
    [string]$Repository = 'calumrees99/bookings',
    [string]$AppName = "$($Repository.Split('/')[0])-claude",
    [int]$Port = 8765
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$env:REPOSITORY = $Repository
$compose = @('compose', '--file', (Join-Path $PSScriptRoot '../containers/claude/compose.yaml'))

function Invoke-Docker {
    param([string[]]$Arguments, [string]$Problem)
    & docker @compose @Arguments
    if ($LASTEXITCODE -ne 0) { throw $Problem }
}

# Serves one page on this computer that sends the app's settings to GitHub, then waits for GitHub's reply.
function Get-AppCode {
    $site = "http://localhost:$Port"
    $state = [guid]::NewGuid().ToString('N')
    $manifest = @{
        name                = $AppName
        url                 = "https://github.com/$Repository"
        description         = "Opens Claude's pull requests on $Repository."
        redirect_url        = "$site/created"
        public              = $false
        # GitHub wants an address here even though the webhook is off.
        hook_attributes     = @{ url = "https://github.com/$Repository"; active = $false }
        default_permissions = @{
            actions         = 'read'
            checks          = 'read'
            contents        = 'write'
            issues          = 'write'
            metadata        = 'read'
            pull_requests   = 'write'
            security_events = 'read'
        }
    } | ConvertTo-Json -Depth 5 -Compress
    $page = '<!doctype html><title>Create the GitHub App</title>' +
        "<form method=""post"" action=""https://github.com/settings/apps/new?state=$state"">" +
        "<input type=""hidden"" name=""manifest"" value=""$([System.Net.WebUtility]::HtmlEncode($manifest))"">" +
        '<button>Continue to GitHub</button></form><script>document.forms[0].submit()</script>'

    $listener = New-Object System.Net.HttpListener
    $listener.Prefixes.Add("$site/")
    $listener.Start()
    try {
        Start-Process "$site/"
        $deadline = (Get-Date).AddMinutes(15)
        while ($true) {
            $request = $listener.GetContextAsync()
            while (-not $request.Wait(500)) {
                if ((Get-Date) -gt $deadline) { throw 'The app was not created within 15 minutes. Run this script again.' }
            }
            $context = $request.Result
            $query = $context.Request.QueryString
            $created = $context.Request.Url.AbsolutePath -eq '/created' -and $query['state'] -eq $state -and $query['code']
            $html = $page
            if ($created) { $html = '<!doctype html><title>Created</title><p>The app is created. Go back to PowerShell.' }
            $bytes = [System.Text.Encoding]::UTF8.GetBytes($html)
            $context.Response.ContentType = 'text/html; charset=utf-8'
            $context.Response.OutputStream.Write($bytes, 0, $bytes.Length)
            $context.Response.Close()
            if ($created) { return $query['code'] }
        }
    }
    finally { $listener.Stop() }
}

foreach ($tool in 'docker', 'gh') {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool is not installed." }
}
$rules = & gh api --hostname github.com "repos/$Repository/rules/branches/main"
if ($LASTEXITCODE -ne 0) { throw 'Could not read the rules on main. Sign in with: gh auth login' }
$rules = ($rules -join "`n") | ConvertFrom-Json
$checks = ($rules | Where-Object { $_.type -eq 'required_status_checks' }).parameters.required_status_checks.context
if ($checks -notcontains 'Spec approved') {
    throw 'Run Enable-SpecApprovedCheck.ps1 first. Without it, unapproved work could merge by itself.'
}
& docker info --format '{{.ServerVersion}}' | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Docker is not running. Start Docker Desktop, then run this script again.' }

Write-Host 'Building the container. The first time takes several minutes.'
Invoke-Docker @('build') 'The container did not build.'

# 1. Create the app, unless an earlier run did.
$token = @('run', '--rm', '-T', '--no-deps', 'github-token', 'github-token')
$slug = & docker @compose @token slug
if ($LASTEXITCODE -ne 0) {
    Write-Host 'In the browser, choose "Create GitHub App".'
    $code = Get-AppCode
    $slug = Invoke-Docker ($token + 'register', $code) 'GitHub did not hand over the new app.'
}
Write-Host "OK    The app $slug exists" -ForegroundColor Green

# 2. Install it on this repository only.
if (-not (& docker @compose @token installed)) {
    Write-Host "In the browser, choose 'Only select repositories', pick $Repository, then choose Install."
    Start-Process "https://github.com/apps/$slug/installations/new"
}
Invoke-Docker ($token + 'wait') 'The app is not installed on the repository.'
Write-Host "OK    The app is installed on $Repository" -ForegroundColor Green

# 3. Prove what it can do. Auto-merge stays off until GitHub has refused a guardrail change without approval.
$prove = @('run', '--rm', '-T', 'claude', 'prove-identity')
$guardrails = Join-Path $PSScriptRoot 'Set-GitHubGuardrails.ps1'
Invoke-Docker ($prove + 'limits') 'The check on what the app can do did not pass. No rules have changed.'
& $guardrails -Repository $Repository -OwnerApproval
if ($LASTEXITCODE -ne 0) { throw 'The guardrails script reported a problem. See the FAIL lines above.' }
Invoke-Docker ($prove + 'open') 'The test pull requests could not be opened. Auto-merge is still off.'
Invoke-Docker ($prove + 'guard') 'The guardrail test did not pass. Auto-merge is still off.'

# 4. Turn auto-merge on, and watch an ordinary pull request use it.
& $guardrails -Repository $Repository -AutoMerge
if ($LASTEXITCODE -ne 0) { throw 'The guardrails script reported a problem. See the FAIL lines above.' }
Invoke-Docker @('up', '--detach', 'auto-merge') 'The auto-merge container did not start.'
Invoke-Docker ($prove + 'auto') 'Auto-merge is on, but the ordinary pull request did not merge by itself.'

Write-Host ''
Write-Host 'Done. Approve the guardrail pull request above. It should then merge by itself.'
Write-Host 'To start Claude: docker compose --file containers/claude/compose.yaml run --rm claude'
