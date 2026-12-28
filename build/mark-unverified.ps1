<#
.SYNOPSIS
  Full CI run: the build job uploads the installer and the add-in BEFORE the test jobs have finished, so it marks them
  "not verified by tests yet". The last job takes the mark off again, only when every test job of the run is green.

.DESCRIPTION
  Mark: every AIchatREVIT-Setup-*.exe under -Path gets the suffix -chua-qua-test, and latest.json is renamed to
  latest-chua-qua-test.json. Nothing found is not an error (the build may have failed before packing).
  -Restore: the opposite. No marked installer under -Path is an error.

.EXAMPLE
  ./build/mark-unverified.ps1 -Path out
  ./build/mark-unverified.ps1 -Path out -Restore
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Path,
    [switch]$Restore
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$suffix = '-chua-qua-test'
if (-not (Test-Path -LiteralPath $Path)) {
    if ($Restore) { throw "Nothing to restore: $Path does not exist" }
    exit 0
}

$installers = 0
foreach ($file in @(Get-ChildItem -LiteralPath $Path -Recurse -File)) {
    $isInstaller = $file.Name -like 'AIchatREVIT-Setup-*.exe'
    if (-not $isInstaller -and $file.Name -ne 'latest.json' -and $file.Name -ne "latest$suffix.json") { continue }
    $marked = $file.BaseName.EndsWith($suffix)
    if ($Restore) {
        if (-not $marked) { continue }
        $newName = $file.BaseName.Substring(0, $file.BaseName.Length - $suffix.Length) + $file.Extension
    }
    else {
        if ($marked) { continue }
        $newName = $file.BaseName + $suffix + $file.Extension
    }
    Rename-Item -LiteralPath $file.FullName -NewName $newName
    Write-Host "   $($file.Name) -> $newName"
    if ($isInstaller) { $installers++ }
}

if ($Restore -and $installers -eq 0) { throw "No installer marked $suffix under $Path" }
