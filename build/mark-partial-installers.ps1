<#
.SYNOPSIS
  Renames the installer files of a run that is not a full run, so nobody takes them for a release build.

.DESCRIPTION
  Called by .github/workflows/ci.yml after the install tests and before the uploads, only when the scope is not "full".
  Every .exe in out/installer and out/installer-thu gets the suffix -chi-2024-chua-du ("only Revit 2024 checked, not
  complete"). latest.json (the file that goes with a public release) is removed.

.EXAMPLE
  ./build/mark-partial-installers.ps1 -OutRoot out
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$OutRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$suffix = '-chi-2024-chua-du'
foreach ($folder in @('installer', 'installer-thu')) {
    $directory = Join-Path $OutRoot $folder
    if (-not (Test-Path -LiteralPath $directory)) { continue }
    foreach ($file in @(Get-ChildItem -LiteralPath $directory -File -Filter '*.exe')) {
        if ($file.BaseName.EndsWith($suffix)) { continue }
        $newName = $file.BaseName + $suffix + $file.Extension
        Rename-Item -LiteralPath $file.FullName -NewName $newName
        Write-Host "   $($file.Name) -> $newName"
    }
    $latest = Join-Path $directory 'latest.json'
    if (Test-Path -LiteralPath $latest) { Remove-Item -LiteralPath $latest -Force }
}
