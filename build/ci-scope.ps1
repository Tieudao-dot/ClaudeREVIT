<#
.SYNOPSIS
  Decides which parts of the CI run (called by .github/workflows/ci.yml, first step after checkout).

.DESCRIPTION
  Writes these outputs to $GITHUB_OUTPUT (and a table to $GITHUB_STEP_SUMMARY):
    dotnet     true = build and test (normal push: Revit 2024 and net48 only; see full).
               false = only server/apps-script (and docs) changed: the Node tests are enough.
    full       true = full run: four Revit versions, net48 / net8.0 / net10.0, all tests, installer, signing test.
    installer  true = build the four versions, pack the installer and run the real install / uninstall test, temporary
               Windows user and loopback probe. Always true in a full run; in a normal run only when installer/** changed.
    ui         true = take the UI snapshots (full run only).
    pdf        true = run the PDF probe (full run only).
  The Node tests of server/apps-script always run (a few seconds). Nothing is deleted: a check that is not scheduled is
  only moved to a later run (a final run), and the log says why and how to turn it on.

  A run is "full" (every check on) when one of these is true:
    - started by hand (Actions > CI > Run workflow) with the input full = true;
    - the branch is main (the official build);
    - the branch is a merge branch of a round: rvt/*-gop* (including rvt/lv1-gop*);
    - a changed file is part of the CI or build machinery itself: .github/**, build.ps1 or build/**.
  Otherwise the run is "normal" (owner, 23/12/2026): Node tests, Revit 2024, tests on net48. The only exception: a changed
  file under installer/ turns the install test on. A release needs one green full run (docs/ban-giao/ci-rut-ngan.md).

  Changed files: git diff --name-only <before> <sha> for a push. When they cannot be known (first push of a new branch,
  before = 000..., the old commit cannot be fetched, git fails) the run is normal and a warning says that an installer/
  change could not be detected. No third-party action is used.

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

# Paths as git prints them, with /. The CI and build machinery turns the whole full run on; installer/ adds the install test.
$fullPattern = '^\.github/|^build\.ps1$|^build/'
$installerPattern = '^installer/'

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
$isFinalBranch = ($Branch -like 'rvt/*-gop*')
# main is where the official installer is built: always the full run (exact, case-sensitive name).
$isMain = ($Branch -ceq 'main')
$changes = Get-ChangedFiles

$scope = [ordered]@{ dotnet = $false; full = $false; installer = $false; ui = $false; pdf = $false }
$reasons = New-Object System.Collections.Generic.List[string]
$warning = ''

if ($isFull -or $isFinalBranch -or $isMain) {
    foreach ($key in @($scope.Keys)) { $scope[$key] = $true }
    $reasons.Add($(if ($isFull) { 'full run: input full = true' } elseif ($isMain) { 'full run: main branch (official build)' } else { "full run: merge branch $Branch" }))
}
elseif (-not $changes.Known) {
    $scope['dotnet'] = $true
    $reasons.Add("normal run, changed files unknown ($($changes.Why))")
    if ($EventName -eq 'push') {
        $warning = 'Changed files are unknown, so an installer/ change was NOT detected and the install test did not run. Run a full run before a release.'
    }
}
else {
    $relevant = @($changes.Files | Where-Object { $_ -notmatch $docPattern -and $_ -notmatch $nodePattern })
    $machinery = @($relevant | Where-Object { $_ -match $fullPattern } | Select-Object -First 3)
    if ($machinery.Count -gt 0) {
        foreach ($key in @($scope.Keys)) { $scope[$key] = $true }
        $reasons.Add("full run: CI / build files changed: $($machinery -join ', ')")
        # The concurrency group of the workflow cannot see changed files, so this full run is not protected.
        $warning = 'Full run started by CI / build files: a newer push to this branch CANCELS it, and that push will not see these files. Wait for it to finish before pushing again, or push a merge branch rvt/*-gop*.'
    }
    elseif ($changes.Files.Count -gt 0 -and $relevant.Count -eq 0) {
        $reasons.Add('only documentation and/or server/apps-script changed: Node tests only, no .NET build')
    }
    else {
        $scope['dotnet'] = $true
        $reasons.Add("normal run: $($relevant.Count) changed file(s) outside docs and server/apps-script")
        $hit = @($relevant | Where-Object { $_ -match $installerPattern } | Select-Object -First 3)
        if ($hit.Count -gt 0) {
            $scope['installer'] = $true
            $reasons.Add("install test on: $($hit -join ', ')")
        }
    }
}

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('== CI scope')
$lines.Add("   event=$EventName branch=$Branch full=$isFull")
foreach ($reason in $reasons) { $lines.Add("   why: $reason") }
$descriptions = [ordered]@{
    dotnet    = 'Build and tests (normal run: Revit 2024, net48, without HistoryRandomTests)'
    full      = 'Four Revit versions, net48 / net8.0 / net10.0, all tests, installer, signing test'
    installer = 'Installer build, real install / uninstall test, temporary Windows user, loopback probe'
    ui        = 'UI snapshots of the chat window'
    pdf       = 'PDF probe of the drawing skills'
}
foreach ($key in $scope.Keys) {
    $state = if ($scope[$key]) { 'RUN' } elseif ($key -eq 'dotnet') { 'NOT NEEDED (nothing to build in this change)' } else { 'MOVED TO A FULL RUN (not a pass)' }
    $lines.Add(("   {0,-9} {1}: {2}" -f $key, $state, $descriptions[$key]))
}
$lines.Add('   Node tests of server/apps-script: always run.')
if (-not $scope['full']) {
    $lines.Add('   To run every check: push a merge branch rvt/*-gop*, or Actions > CI > Run workflow > full = true.')
}
if ($warning) { $lines.Add("::warning title=CI scope::$warning") }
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
