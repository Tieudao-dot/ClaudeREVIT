<#
.SYNOPSIS
  Decides which parts of the CI run (called by .github/workflows/ci.yml, first step after checkout).

.DESCRIPTION
  Writes these outputs to $GITHUB_OUTPUT (and a table to $GITHUB_STEP_SUMMARY):
    dotnet     true = build the four Revit versions, run all tests, pack the installer, save artifacts.
               false = only server/apps-script (and docs) changed: the Node tests are enough.
    installer  true = run the heavy installer checks: real install / uninstall test, temporary Windows user, loopback probe
               as a standard user, signing test.
    ui         true = take the UI snapshots.
    pdf        true = run the PDF probe.
  The Node tests of server/apps-script always run (a few seconds). Nothing is deleted: a check that is not scheduled is
  only moved to a later run (a final run), and the log says why and how to turn it on.

  A run is "final" (every heavy check on) when one of these is true:
    - started by hand (Actions > CI > Run workflow) with the input full = true;
    - the branch is a merge branch of a round: rvt/*-gop* (including rvt/lv1-gop*);
    - the branch is the trial-release branch `ban-thu` (16/12/2026, docs/huong-dan-dang-ban-thu.md): a build that may be
      published always runs every check. The job that publishes also demands that none of them was skipped.
  Otherwise a heavy check runs only when a changed file is in its area (see the patterns below). Branches rvt/*-test get
  the normal level plus the heavy checks their changed files ask for.

  Changed files: git diff --name-only <before> <sha> for a push. When they cannot be known (first push of a new branch,
  before = 000..., the old commit cannot be fetched, git fails) everything runs: the safe choice.
  No third-party action is used.

.EXAMPLE
  ./build/ci-scope.ps1 -EventName push -Branch rvt/x-test -Before <sha> -Sha <sha>
  ./build/ci-scope.ps1 -EventName push -Branch rvt/x -ChangedFile @('server/apps-script/Code.js') -OutputFile $null
#>
[CmdletBinding()]
param(
    [string]$EventName = 'push',
    [string]$Branch = '',
    [string]$Before = '',
    [string]$Sha = 'HEAD',
    [string]$Full = 'false',
    # For tests and dry runs: when given, git is not asked.
    [string[]]$ChangedFile = $null,
    [string]$OutputFile = $env:GITHUB_OUTPUT,
    [string]$SummaryFile = $env:GITHUB_STEP_SUMMARY
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Files that never need a build: documentation (same idea as paths-ignore in the workflow).
$docPattern = '^docs/|\.md$'
# Node server of the device management (server/apps-script): its own tests, no .NET.
$nodePattern = '^server/apps-script/'

# Areas of the heavy checks (paths as git prints them, with /).
$heavyPatterns = [ordered]@{
    installer = @(
        '^installer/',
        '^tests/AIchatREVIT\.InstallerTest/',
        '^tests/AIchatREVIT\.LoopbackProbe/',
        '^build\.ps1$',
        '^Directory\.Build\.props$',
        '^global\.json$',
        '^build/',
        '^src/AIchatREVIT\.Addin/AIchatREVIT\.addin$',
        '^src/AIchatREVIT\.Addin/DefaultSkills/',
        '^\.github/'
    )
    ui        = @(
        '^src/AIchatREVIT\.Chat/',
        '^src/AIchatREVIT\.Chat\.Core/',
        '^tests/AIchatREVIT\.UiSnapshot/',
        '^build/',
        '^\.github/'
    )
    pdf       = @(
        '^tests/AIchatREVIT\.PdfProbe/',
        '^src/AIchatREVIT\.Skills/.*(Pdf|Xps)',
        '^build/',
        '^\.github/'
    )
}

function Get-ChangedFiles {
    # Returns @{ Known = $true/$false; Files = string[]; Why = string }
    if ($null -ne $ChangedFile) {
        return @{ Known = $true; Files = @($ChangedFile | Where-Object { $_ }); Why = 'given on the command line' }
    }
    if ($EventName -ne 'push') {
        return @{ Known = $false; Files = @(); Why = "event $EventName has no previous commit" }
    }
    if (-not $Before -or $Before -match '^0+$') {
        return @{ Known = $false; Files = @(); Why = 'first push of this branch (no previous commit)' }
    }
    & git cat-file -e "$Before^{commit}" 2>$null
    if ($LASTEXITCODE -ne 0) {
        & git fetch --no-tags --depth=1 origin $Before 2>$null | Out-Null
        & git cat-file -e "$Before^{commit}" 2>$null
        if ($LASTEXITCODE -ne 0) {
            return @{ Known = $false; Files = @(); Why = "previous commit $Before cannot be fetched (forced push?)" }
        }
    }
    # core.quotepath=false and -z: git otherwise prints a path with non-ASCII letters (Vietnamese names) as "\303\240..." in quotes,
    # which no pattern below matches (a changed installer/ file with an accent would not turn the installer check on).
    $raw = (& git -c core.quotepath=false diff --name-only -z $Before $Sha 2>$null) -join ''
    if ($LASTEXITCODE -ne 0) {
        return @{ Known = $false; Files = @(); Why = 'git diff failed' }
    }
    $files = @($raw -split "`0")
    return @{ Known = $true; Files = @($files | Where-Object { $_ }); Why = "git diff $($Before.Substring(0, [Math]::Min(8, $Before.Length)))..$($Sha.Substring(0, [Math]::Min(8, $Sha.Length)))" }
}

$isFull = ("$Full".Trim().ToLowerInvariant() -eq 'true')
$isFinalBranch = (($Branch -like 'rvt/*-gop*') -or ($Branch -ceq 'ban-thu'))
$changes = Get-ChangedFiles

$scope = [ordered]@{ dotnet = $false; installer = $false; ui = $false; pdf = $false }
$reasons = New-Object System.Collections.Generic.List[string]

if ($isFull) {
    foreach ($key in @($scope.Keys)) { $scope[$key] = $true }
    $reasons.Add('final run: input full = true')
}
elseif ($isFinalBranch) {
    foreach ($key in @($scope.Keys)) { $scope[$key] = $true }
    $reasons.Add("final run: merge branch or trial-release branch $Branch")
}
elseif (-not $changes.Known) {
    if ($EventName -eq 'push') {
        # Cannot tell what changed: run everything.
        foreach ($key in @($scope.Keys)) { $scope[$key] = $true }
        $reasons.Add("changed files unknown ($($changes.Why)): everything runs")
    }
    else {
        # Run by hand without full: normal level (build and all tests), no heavy check.
        $scope['dotnet'] = $true
        $reasons.Add("run by hand without full: normal level ($($changes.Why))")
    }
}
else {
    $relevant = @($changes.Files | Where-Object { $_ -notmatch $docPattern -and $_ -notmatch $nodePattern })
    if ($changes.Files.Count -eq 0) {
        # An empty change (empty commit): nothing says what to skip.
        foreach ($key in @($scope.Keys)) { $scope[$key] = $true }
        $reasons.Add('no changed file listed: everything runs')
    }
    elseif ($relevant.Count -eq 0) {
        $reasons.Add('only documentation and/or server/apps-script changed: Node tests only, no .NET build')
    }
    else {
        $scope['dotnet'] = $true
        $reasons.Add("$($relevant.Count) changed file(s) outside docs and server/apps-script: build and all tests")
        foreach ($area in $heavyPatterns.Keys) {
            $hit = @($relevant | Where-Object { $file = $_; $heavyPatterns[$area] | Where-Object { $file -match $_ } } | Select-Object -First 3)
            if ($hit.Count -gt 0) {
                $scope[$area] = $true
                $reasons.Add("heavy check '$area' on: $($hit -join ', ')")
            }
        }
    }
}

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('== CI scope')
$lines.Add("   event=$EventName branch=$Branch full=$isFull")
foreach ($reason in $reasons) { $lines.Add("   why: $reason") }
$descriptions = [ordered]@{
    dotnet    = 'Build four Revit versions, all tests (net48, net8.0, net10.0), pack installers, save artifacts'
    installer = 'Real install / uninstall test, temporary Windows user, loopback probe, signing test'
    ui        = 'UI snapshots of the chat window'
    pdf       = 'PDF probe of the drawing skills'
}
foreach ($key in $scope.Keys) {
    $state = if ($scope[$key]) { 'RUN' } elseif ($key -eq 'dotnet') { 'NOT NEEDED (nothing to build in this change)' } else { 'MOVED TO A FINAL RUN (not a pass)' }
    $lines.Add(("   {0,-9} {1}: {2}" -f $key, $state, $descriptions[$key]))
}
$lines.Add('   Node tests of server/apps-script: always run.')
if (-not ($scope['installer'] -and $scope['ui'] -and $scope['pdf'] -and $scope['dotnet'])) {
    $lines.Add('   To run every check: Actions > CI > Run workflow > full = true, or push a merge branch rvt/*-gop*.')
}
foreach ($line in $lines) { Write-Host $line }

if ($OutputFile) {
    foreach ($key in $scope.Keys) {
        ("{0}={1}" -f $key, $scope[$key].ToString().ToLowerInvariant()) | Out-File -FilePath $OutputFile -Append -Encoding utf8
    }
}
if ($SummaryFile) {
    ('### CI scope' + [Environment]::NewLine + '```' + [Environment]::NewLine + ($lines -join [Environment]::NewLine) + [Environment]::NewLine + '```') |
        Out-File -FilePath $SummaryFile -Append -Encoding utf8
}
