<#
.SYNOPSIS
  Answer "does listening on 127.0.0.1 need admin rights on Windows?" for net48, net8.0 and net10.0.

.DESCRIPTION
  GitHub's Windows runners run as an administrator, so a normal test run cannot answer the question.
  This script runs ClaudeREVIT.LoopbackProbe twice per framework:
    1. as the current user (on CI: an elevated administrator);
    2. as a temporary standard (non-admin) local user created for this run and deleted afterwards.
  For (2) it first tries Start-Process -Credential; if that fails it falls back to a one-off scheduled task
  (the temporary user is added to "Performance Log Users", a non-admin group that may log on as a batch job).
  Results go to -OutDir (one file per framework and user, plus loopback-summary.txt).
  Windows only. Messages are ASCII on purpose (Windows PowerShell 5.1 reads files without BOM as ANSI).
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [Parameter(Mandatory = $true)][string]$OutDir
)

$ErrorActionPreference = 'Stop'
$frameworks = @('net48', 'net8.0', 'net10.0')
$project = Join-Path $PSScriptRoot 'ClaudeREVIT.LoopbackProbe.csproj'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$OutDir = (Resolve-Path $OutDir).Path
$summary = Join-Path $OutDir 'loopback-summary.txt'
Set-Content -Path $summary -Value 'ClaudeREVIT loopback probe summary' -Encoding utf8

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

& dotnet build $project -c $Configuration -nologo
if ($LASTEXITCODE -ne 0) { throw 'Building the loopback probe failed' }

# Copy the probe to a folder every local user can read and write.
$work = Join-Path $env:SystemDrive 'crprobe'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Path $work | Out-Null
foreach ($tfm in $frameworks) {
    Copy-Item (Join-Path $PSScriptRoot "bin/$Configuration/$tfm") (Join-Path $work $tfm) -Recurse
}
& icacls $work /grant '*S-1-5-32-545:(OI)(CI)M' /T /Q | Out-Null   # BUILTIN\Users: modify

# 1. Current user.
foreach ($tfm in $frameworks) {
    $exe = Join-Path $work "$tfm\ClaudeREVIT.LoopbackProbe.exe"
    $file = Join-Path $OutDir "loopback-$tfm-current-user.txt"
    & $exe --out $file | Out-Null
    Write-ResultFile "$tfm, current user (exit code $LASTEXITCODE)" $file
}

# 2. Temporary standard user.
$user = 'crprobe'
$password = 'Aa1!' + ([guid]::NewGuid().ToString('N').Substring(0, 10))   # 14 chars: no prompt from "net user"
$method = 'none'
try {
    & net user $user $password /add | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "net user /add failed ($LASTEXITCODE)" }

    $secure = ConvertTo-SecureString $password -AsPlainText -Force
    $credential = New-Object System.Management.Automation.PSCredential($user, $secure)

    try {
        foreach ($tfm in $frameworks) {
            $exe = Join-Path $work "$tfm\ClaudeREVIT.LoopbackProbe.exe"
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
        & net localgroup $batchGroup $user /add | Out-Null

        $done = Join-Path $work 'done.txt'
        $cmdFile = Join-Path $work 'run-probes.cmd'
        $lines = @('@echo off')
        foreach ($tfm in $frameworks) {
            $lines += "`"$work\$tfm\ClaudeREVIT.LoopbackProbe.exe`" --out `"$work\result-$tfm.txt`""
        }
        $lines += "echo done> `"$done`""
        Set-Content -Path $cmdFile -Value $lines -Encoding ascii

        & schtasks /Create /TN CRProbe /TR $cmdFile /SC ONCE /ST 23:59 /RU $user /RP $password /F | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "schtasks /Create failed ($LASTEXITCODE)" }
        & schtasks /Run /TN CRProbe | Out-Null
        $deadline = (Get-Date).AddSeconds(120)
        while (-not (Test-Path $done) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 2 }
        & schtasks /Delete /TN CRProbe /F | Out-Null
        $method = 'scheduled task'
    }
}
catch {
    Write-Log "Could not run the probe as a standard user: $($_.Exception.Message)"
}
finally {
    & net user $user /delete 2>$null | Out-Null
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
