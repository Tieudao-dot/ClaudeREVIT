<#
.SYNOPSIS
  Fails when a test pass of build.ps1 did not execute a single test on one of the expected frameworks.

.DESCRIPTION
  "dotnet test --filter" exits 0 when the filter matches nothing, so a wrong filter or a lost trait would look green.
  Reads every .trx under -ResultsDirectory: the number of executed tests from <Counters executed="...">, the framework
  from the folder of the test assembly (<UnitTest storage="...\bin\Release\net48\x.dll">).

.EXAMPLE
  ./build/check-test-results.ps1 -ResultsDirectory out/_kiem-tra/test/flaky -Framework net48 -Pass flaky
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ResultsDirectory,
    [Parameter(Mandatory = $true)][string[]]$Framework,
    [string]$Pass = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$executed = @{}
foreach ($file in @(Get-ChildItem -LiteralPath $ResultsDirectory -Recurse -File -Filter '*.trx' -ErrorAction SilentlyContinue)) {
    $trx = [xml](Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8)
    $counters = $trx.SelectSingleNode("//*[local-name()='Counters']")
    $unit = $trx.SelectSingleNode("//*[local-name()='UnitTest'][@storage]")
    if ($null -eq $counters -or $null -eq $unit) { continue }
    $parts = @($unit.GetAttribute('storage') -split '[\\/]')
    if ($parts.Count -lt 2) { continue }
    $name = $parts[$parts.Count - 2].ToLowerInvariant()
    if (-not $executed.ContainsKey($name)) { $executed[$name] = 0 }
    $executed[$name] += [int]$counters.GetAttribute('executed')
}

$empty = @()
foreach ($name in $Framework) {
    $count = 0
    if ($executed.ContainsKey($name.ToLowerInvariant())) { $count = $executed[$name.ToLowerInvariant()] }
    Write-Host "   Test pass '$Pass' ${name}: $count test(s) executed"
    if ($count -lt 1) { $empty += $name }
}
if ($empty.Count -gt 0) {
    throw "Test pass '$Pass' executed no test on $($empty -join ', ') (results: $ResultsDirectory)"
}
