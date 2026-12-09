<#
.SYNOPSIS
  Build AIchatREVIT for every supported Revit version, run the tests and lay out the add-in in out/.

.DESCRIPTION
  1. Check that no Autodesk file, certificate, key or Revit model is tracked by git.
  2. Build src/AIchatREVIT.Addin once per Revit version (2024 net48, 2025/2026 net8.0-windows, 2027 net10.0-windows).
     The project itself copies each build to out/Revit<version>/ (AIchatREVIT.addin + AIchatREVIT/*.dll).
  3. Run tests/AIchatREVIT.Tests (net48, net8.0, net10.0 on Windows) and save .trx files to out/_kiem-tra/test.
  4. Check out/ again for Autodesk files.
  Messages are ASCII on purpose so Windows PowerShell 5.1 reads this file correctly without a BOM.

.EXAMPLE
  ./build.ps1
  ./build.ps1 -RevitVersions 2025 -SkipTests
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string[]]$RevitVersions = @('2024', '2025', '2026', '2027'),
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = $PSScriptRoot
$out = Join-Path $root 'out'
$forbiddenPattern = '(?i)(^|[\\/])(RevitAPI[^\\/]*\.dll|RevitAPIUI[^\\/]*\.dll|AdWindows\.dll|UIFramework[^\\/]*\.dll|[^\\/]*\.(pfx|p12|pem|snk|key|rvt|rfa|rte|rft))$'

function Invoke-Dotnet {
    param([Parameter(Mandatory = $true)][string[]]$Arguments)
    Write-Host ">> dotnet $($Arguments -join ' ')"
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE"
    }
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

Write-Host '== 1. Check tracked files'
$tracked = @(& git -C $root ls-files)
if ($LASTEXITCODE -ne 0) { throw 'git ls-files failed' }
$bad = @($tracked | Where-Object { $_ -match $forbiddenPattern })
if ($bad.Count -gt 0) {
    throw "Forbidden files are tracked by git: $($bad -join ', ')"
}
Write-Host "   OK: $($tracked.Count) tracked files, none forbidden."

if (Test-Path $out) {
    Remove-Item $out -Recurse -Force
}

Write-Host '== 2. Build the add-in for each Revit version'
foreach ($version in $RevitVersions) {
    Invoke-Dotnet @('build', (Join-Path $root 'src/AIchatREVIT.Addin/AIchatREVIT.Addin.csproj'), '-c', $Configuration, "-p:RevitVersion=$version", '-nologo')
    $manifest = Join-Path $out "Revit$version/AIchatREVIT.addin"
    $dll = Join-Path $out "Revit$version/AIchatREVIT/AIchatREVIT.Addin.dll"
    if (-not (Test-Path $manifest) -or -not (Test-Path $dll)) {
        throw "Add-in layout for Revit $version is missing in out/"
    }
}

if (-not $SkipTests) {
    Write-Host '== 3. Run tests'
    $results = Join-Path $out '_kiem-tra/test'
    Invoke-Dotnet @('test', (Join-Path $root 'tests/AIchatREVIT.Tests/AIchatREVIT.Tests.csproj'), '-c', $Configuration, '-nologo', '--logger', 'trx;LogFilePrefix=AIchatREVIT.Tests', '--logger', 'console;verbosity=detailed', '--results-directory', $results)
}

Write-Host '== 4. Check out/ for Autodesk files'
$badOut = @(Get-ChildItem $out -Recurse -File | Where-Object { $_.FullName -match $forbiddenPattern })
if ($badOut.Count -gt 0) {
    throw "Forbidden files found in out/: $($badOut.FullName -join ', ')"
}

# HUONG-DAN-THU.md is the newest stage checklist (BuildLayoutTests checks it); earlier checklists that still need a manual run sit next to it.
$readme = Join-Path $root 'docs/checklist-gd5.md'
if (Test-Path $readme) {
    Copy-Item $readme (Join-Path $out 'HUONG-DAN-THU.md')
}
$gd4Checklist = Join-Path $root 'docs/checklist-gd4.md'
if (Test-Path $gd4Checklist) {
    Copy-Item $gd4Checklist (Join-Path $out 'HUONG-DAN-THU-GD4.md')
}

# Stage 5 (drawing skills): sample skills must sit next to the add-in DLL; copy the stage 5 checklist and the skill guide.
foreach ($version in $RevitVersions) {
    $skills = @(Get-ChildItem (Join-Path $out "Revit$version/AIchatREVIT/skills") -Recurse -File -Filter 'SKILL.md' -ErrorAction SilentlyContinue)
    if ($skills.Count -lt 1) {
        throw "Sample drawing skills are missing in out/Revit$version/AIchatREVIT/skills"
    }
}
foreach ($doc in @(@('docs/checklist-gd5.md', 'HUONG-DAN-THU-GD5.md'), @('docs/viet-skill-ve.md', 'VIET-SKILL-VE.md'))) {
    $source = Join-Path $root $doc[0]
    if (Test-Path $source) {
        Copy-Item $source (Join-Path $out $doc[1])
    }
}

Write-Host '== Done. Contents of out/:'
Get-ChildItem $out -Recurse -File | ForEach-Object { $_.FullName.Substring($out.Length + 1) } | Sort-Object | ForEach-Object { Write-Host "   $_" }
