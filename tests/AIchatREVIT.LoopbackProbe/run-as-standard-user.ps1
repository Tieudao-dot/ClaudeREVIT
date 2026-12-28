<#
.SYNOPSIS
  Answer "does listening on 127.0.0.1 need admin rights on Windows?" for net48, net8.0 and net10.0.

.DESCRIPTION
  GitHub's Windows runners run as an administrator, so a normal test run cannot answer the question.
  This script runs AIchatREVIT.LoopbackProbe twice per framework:
    1. as the current user (on CI: an elevated administrator);
    2. as a temporary standard (non-admin) local user created for this run and deleted afterwards.
  For (2) it first tries Start-Process -Credential; if that fails it falls back to a one-off scheduled task
  (the temporary user is added to "Performance Log Users", a non-admin group that may log on as a batch job).
  Results go to -OutDir (one file per framework and user, plus loopback-summary.txt).

  SAFETY. The script creates and deletes a local Windows account, so it refuses to do anything unless ALL hold:
    - it runs on a GitHub-hosted runner (GITHUB_ACTIONS=true and RUNNER_ENVIRONMENT=github-hosted);
    - the switch -CreateTemporaryUser is given explicitly;
    - the process is elevated (administrator).
  The account and the work folder get a random name; the script deletes only the account, task and folder it
  created itself. The password is random, never printed, and masked in the GitHub log.
  Messages are ASCII on purpose (Windows PowerShell 5.1 reads files without BOM as ANSI).

.EXAMPLE
  ./tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1 -CreateTemporaryUser -OutDir out/_kiem-tra/loopback
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [Parameter(Mandatory = $true)][string]$OutDir,
    [switch]$CreateTemporaryUser
)

$ErrorActionPreference = 'Stop'
$frameworks = @('net48', 'net8.0', 'net10.0')
$project = Join-Path $PSScriptRoot 'AIchatREVIT.LoopbackProbe.csproj'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$OutDir = (Resolve-Path $OutDir).Path
$summary = Join-Path $OutDir 'loopback-summary.txt'
Set-Content -Path $summary -Value 'AIchatREVIT loopback probe summary' -Encoding utf8

function Write-Log([string]$text) {
    Write-Host $text
    Add-Content -Path $summary -Value $text -Encoding utf8
}

function Write-ResultFile([string]$label, [string]$file) {
    Write-Log "--- $label"
    if (Test-Path $file) {
        Get-Content $file | ForEach-Object { Write-Log "    $_" }
    }
    else {
        Write-Log '    (no result file)'
    }
}

# Run a native command without printing its output; return its exit code.
# ErrorActionPreference is relaxed so that text on stderr never aborts the script (Windows PowerShell 5.1).
function Invoke-Quiet([string]$file, [string[]]$arguments) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $file @arguments 2>&1 | Out-Null
        return $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
}

# --- Safety guard: never run on a developer's or customer's machine. ---
$refusal = $null
if ($env:OS -ne 'Windows_NT') {
    $refusal = 'this script only runs on Windows'
}
elseif ($env:GITHUB_ACTIONS -ne 'true') {
    $refusal = "this script only runs inside GitHub Actions (GITHUB_ACTIONS='$env:GITHUB_ACTIONS')"
}
elseif ($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -and -not ($env:RUNNER_ENVIRONMENT -eq 'self-hosted' -and $env:AICHAT_CI_DISPOSABLE_MACHINE -eq 'yes')) {
    # Own (self-hosted) runner: only on a machine its owner has marked as disposable (a clean VM or spare PC without
    # Revit) by setting the machine environment variable AICHAT_CI_DISPOSABLE_MACHINE=yes. See docs/huong-dan-may-ci-rieng.md.
    $refusal = "this script only runs on a GitHub-hosted runner, or on a self-hosted runner whose owner set AICHAT_CI_DISPOSABLE_MACHINE=yes (RUNNER_ENVIRONMENT='$env:RUNNER_ENVIRONMENT')"
}
elseif ($env:RUNNER_ENVIRONMENT -eq 'self-hosted' -and @(Get-ChildItem -Path (Join-Path $env:ProgramFiles 'Autodesk') -Directory -Filter 'Revit*' -ErrorAction SilentlyContinue).Count -gt 0) {
    $refusal = 'a real Autodesk Revit is installed on this self-hosted machine (Program Files\Autodesk\Revit*)'
}
elseif (-not $CreateTemporaryUser) {
    $refusal = 'the switch -CreateTemporaryUser was not given'
}
else {
    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object System.Security.Principal.WindowsPrincipal($identity)
    if (-not $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)) {
        $refusal = 'the process is not elevated (administrator)'
    }
}
if ($null -ne $refusal) {
    Write-Log "Refused: $refusal. Nothing was created or deleted."
    exit 2
}

& dotnet build $project -c $Configuration -nologo
if ($LASTEXITCODE -ne 0) { throw 'Building the loopback probe failed' }

$suffix = [guid]::NewGuid().ToString('N').Substring(0, 8)
$user = 'crp' + $suffix                    # 11 chars, random: never an existing account
$taskName = 'AIchatREVIT-probe-' + $suffix

# Copy the probe to a new folder every local user can read and write.
$work = Join-Path $env:SystemDrive ('crprobe-' + $suffix)
New-Item -ItemType Directory -Path $work | Out-Null
foreach ($tfm in $frameworks) {
    Copy-Item (Join-Path $PSScriptRoot "bin/$Configuration/$tfm") (Join-Path $work $tfm) -Recurse
}
$null = Invoke-Quiet 'icacls' @($work, '/grant', '*S-1-5-32-545:(OI)(CI)M', '/T', '/Q')   # BUILTIN\Users: modify

# 1. Current user.
foreach ($tfm in $frameworks) {
    $exe = Join-Path $work "$tfm\AIchatREVIT.LoopbackProbe.exe"
    $file = Join-Path $OutDir "loopback-$tfm-current-user.txt"
    & $exe --out $file | Out-Null
    Write-ResultFile "$tfm, current user (exit code $LASTEXITCODE)" $file
}

# 2. Temporary standard user.
$password = 'Aa1!' + ([guid]::NewGuid().ToString('N').Substring(0, 10))   # 14 chars: no prompt from "net user"
Write-Host "::add-mask::$password"
$method = 'none'
$userCreated = $false
$taskCreated = $false
try {
    if ((Invoke-Quiet 'net' @('user', $user)) -eq 0) {
        throw "a local account named $user already exists; leaving it alone"
    }
    $code = Invoke-Quiet 'net' @('user', $user, $password, '/add')
    if ($code -ne 0) { throw "net user /add failed ($code)" }
    $userCreated = $true

    $secure = ConvertTo-SecureString $password -AsPlainText -Force
    $credential = New-Object System.Management.Automation.PSCredential($user, $secure)

    try {
        foreach ($tfm in $frameworks) {
            $exe = Join-Path $work "$tfm\AIchatREVIT.LoopbackProbe.exe"
            $file = Join-Path $work "result-$tfm.txt"
            $process = Start-Process -FilePath $exe -ArgumentList @('--out', $file) -Credential $credential -WorkingDirectory $work -Wait -PassThru
            if (-not (Test-Path $file)) { throw "no result file for $tfm (exit code $($process.ExitCode))" }
        }
        $method = 'Start-Process -Credential'
    }
    catch {
        Write-Log "Start-Process -Credential did not work: $($_.Exception.Message)"
        Write-Log 'Falling back to a scheduled task.'

        $batchGroup = ([System.Security.Principal.SecurityIdentifier]'S-1-5-32-559').Translate([System.Security.Principal.NTAccount]).Value.Split('\')[-1]
        $null = Invoke-Quiet 'net' @('localgroup', $batchGroup, $user, '/add')

        $done = Join-Path $work 'done.txt'
        $cmdFile = Join-Path $work 'run-probes.cmd'
        $lines = @('@echo off')
        foreach ($tfm in $frameworks) {
            $lines += "`"$work\$tfm\AIchatREVIT.LoopbackProbe.exe`" --out `"$work\result-$tfm.txt`""
        }
        $lines += "echo done> `"$done`""
        Set-Content -Path $cmdFile -Value $lines -Encoding ascii

        $code = Invoke-Quiet 'schtasks' @('/Create', '/TN', $taskName, '/TR', $cmdFile, '/SC', 'ONCE', '/ST', '23:59', '/RU', $user, '/RP', $password, '/F')
        if ($code -ne 0) { throw "schtasks /Create failed ($code)" }
        $taskCreated = $true
        $code = Invoke-Quiet 'schtasks' @('/Run', '/TN', $taskName)
        if ($code -ne 0) { throw "schtasks /Run failed ($code)" }
        $deadline = (Get-Date).AddSeconds(120)
        while (-not (Test-Path $done) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 2 }
        if (-not (Test-Path $done)) { Write-Log 'Scheduled task did not finish within 120 seconds.' }
        $method = 'scheduled task'
    }
}
catch {
    Write-Log "Could not run the probe as a standard user: $($_.Exception.Message)"
}
finally {
    # Delete only what this run created, even after an error.
    if ($taskCreated) {
        $null = Invoke-Quiet 'schtasks' @('/Delete', '/TN', $taskName, '/F')
    }
    if ($userCreated) {
        $code = Invoke-Quiet 'net' @('user', $user, '/delete')
        if ($code -eq 0) { Write-Log 'Temporary account deleted.' }
        else { Write-Log "WARNING: could not delete the temporary account (net user /delete exit code $code)." }
    }
}

Write-Log "Standard user run method: $method"
foreach ($tfm in $frameworks) {
    $source = Join-Path $work "result-$tfm.txt"
    $target = Join-Path $OutDir "loopback-$tfm-standard-user.txt"
    if (Test-Path $source) { Copy-Item $source $target }
    Write-ResultFile "$tfm, temporary standard user" $target
}

Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
exit 0
