<#
.SYNOPSIS
  Install, reinstall, uninstall and reinstall the AIchatREVIT installer for real, silently, on a GitHub Windows runner.

.DESCRIPTION
  Phase 6 check of installer/AIchatREVIT.iss (see docs/ban-giao/gd6.md). The runner has no Revit, so:
    - most runs pass /REVIT=<versions>, a documented command line parameter of the installer (silent installs on many
      PCs, and this test). Without it the installer relies on its own Revit detection;
    - one run creates a fake "C:\Program Files\Autodesk\Revit 2026\Revit.exe" (a copy of ping.exe) to check the real
      detection without /REVIT, then deletes it;
    - one run starts a copy of ping.exe named Revit.exe to check that setup refuses to run while Revit is open.
  Nothing in the installer behaves differently on CI: no test-only switch, no fake registry key.

  Scenarios (current user, then optionally a temporary standard user):
    1. no Revit found, no /REVIT        -> setup fails, nothing written;
    2. "Revit" running                  -> setup fails, nothing written;
    3. fake Revit 2026 in Program Files -> only 2026 installed, files identical to out/Revit2026;
    4. /REVIT=2024,2025 (over 3)        -> 2024 and 2025 identical to out/, 2026 kept;
    5. user files + damaged dll + old-name manifest, reinstall -> user files kept, dll repaired, old manifest of this
       add-in removed, manifest of another add-in kept;
    6. uninstall                        -> every installed file gone, user files kept, uninstall entry gone;
    7. reinstall /REVIT=2027, uninstall -> works again after an uninstall;
    8. (-StandardUser) the same install / uninstall as a temporary local user who is NOT an administrator.
  Everywhere: no uninstall entry in HKLM, nothing in Program Files.

  SAFETY. The script installs software for the current user, writes into Program Files and (with -StandardUser)
  creates and deletes a local Windows account. It refuses to do anything unless ALL hold: Windows; a GitHub-hosted
  runner (GITHUB_ACTIONS=true, RUNNER_ENVIRONMENT=github-hosted); the switch -RunOnGitHubRunner; an elevated process.
  It deletes only what it created itself. Messages are ASCII (Windows PowerShell 5.1 reads files without BOM as ANSI).

.EXAMPLE
  ./tests/AIchatREVIT.InstallerTest/test-installer.ps1 -Setup 'out/installer/AIchatREVIT-Setup-*.exe' -OutDir out/_kiem-tra/installer -RunOnGitHubRunner
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Setup,
    [Parameter(Mandatory = $true)][string]$OutDir,
    [string]$PackageRoot = 'out',
    [switch]$RunOnGitHubRunner,
    [switch]$StandardUser
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$OutDir = (Resolve-Path $OutDir).Path
$summary = Join-Path $OutDir 'installer-test-summary.txt'
Set-Content -Path $summary -Value 'AIchatREVIT installer test' -Encoding utf8
$failures = New-Object System.Collections.Generic.List[string]

function Write-Log([string]$text) {
    Write-Host $text
    Add-Content -Path $summary -Value $text -Encoding utf8
}

function Test-That([bool]$condition, [string]$message) {
    if ($condition) {
        Write-Log "   ok   $message"
    }
    else {
        Write-Log "   FAIL $message"
        $failures.Add($message)
    }
}

# --- Safety guard: never run on a developer's or customer's machine. ---
$refusal = $null
if ($env:OS -ne 'Windows_NT') {
    $refusal = 'this script only runs on Windows'
}
elseif ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') {
    $refusal = "this script only runs on a GitHub-hosted runner (GITHUB_ACTIONS='$env:GITHUB_ACTIONS', RUNNER_ENVIRONMENT='$env:RUNNER_ENVIRONMENT')"
}
elseif (-not $RunOnGitHubRunner) {
    $refusal = 'the switch -RunOnGitHubRunner was not given'
}
else {
    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object System.Security.Principal.WindowsPrincipal($identity)
    if (-not $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)) {
        $refusal = 'the process is not elevated (administrator)'
    }
}
if ($null -ne $refusal) {
    Write-Log "Refused: $refusal. Nothing was installed, created or deleted."
    exit 2
}

# --- Inputs ---
$setupFiles = @(Get-ChildItem -Path $Setup -File)
if ($setupFiles.Count -ne 1) { throw "Expected exactly one installer for '$Setup', found $($setupFiles.Count)" }
$setupPath = $setupFiles[0].FullName
$PackageRoot = (Resolve-Path $PackageRoot).Path
$iss = Get-Content -Raw -LiteralPath (Join-Path $repo 'installer/AIchatREVIT.iss')
$appGuid = [regex]::Match($iss, '#define AppGuid "([0-9A-F-]+)"').Groups[1].Value
$addInId = [regex]::Match($iss, '#define AddInId "([0-9A-F-]+)"').Groups[1].Value
if (-not $appGuid -or -not $addInId) { throw 'Could not read AppGuid / AddInId from installer/AIchatREVIT.iss' }
$versions = @('2024', '2025', '2026', '2027')
$uninstallKeyName = '{' + $appGuid + '}_is1'
Write-Log "Installer: $setupPath"

# --- Helpers ---
function Get-Areas([string]$appData, [string]$localAppData) {
    return @{
        Addins = Join-Path $appData 'Autodesk\Revit\Addins'
        App    = Join-Path $localAppData 'Programs\AIchatREVIT'
    }
}

function Get-PackageFiles([string]$version) {
    $base = Join-Path $PackageRoot "Revit$version"
    return @(Get-ChildItem -LiteralPath $base -Recurse -File | ForEach-Object { $_.FullName.Substring($base.Length + 1) })
}

function Test-Installed([hashtable]$areas, [string]$version, [string]$label) {
    $missing = 0
    $different = 0
    $files = Get-PackageFiles $version
    foreach ($relative in $files) {
        $source = Join-Path (Join-Path $PackageRoot "Revit$version") $relative
        $target = Join-Path (Join-Path $areas.Addins $version) $relative
        if (-not (Test-Path -LiteralPath $target)) { $missing++; continue }
        if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $target).Hash) { $different++ }
    }
    Test-That (($files.Count -gt 0) -and ($missing -eq 0) -and ($different -eq 0)) "$label Revit ${version}: $($files.Count) files of out/Revit$version installed and identical (missing $missing, different $different)"
}

function Test-NotInstalled([hashtable]$areas, [string]$version, [string]$label) {
    $manifest = Join-Path (Join-Path $areas.Addins $version) 'AIchatREVIT.addin'
    $dll = Join-Path (Join-Path $areas.Addins $version) 'AIchatREVIT\AIchatREVIT.Addin.dll'
    Test-That (-not (Test-Path -LiteralPath $manifest) -and -not (Test-Path -LiteralPath $dll)) "$label Revit ${version}: no AIchatREVIT.addin, no AIchatREVIT.Addin.dll"
}

function Test-NoMachineWideTrace([string]$label) {
    $hklm = @(
        "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\$uninstallKeyName",
        "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\$uninstallKeyName"
    )
    Test-That (-not ($hklm | Where-Object { Test-Path $_ })) "$label no uninstall entry in HKLM"
    $pf = @($env:ProgramFiles, ${env:ProgramFiles(x86)}, $env:ProgramW6432) | Where-Object { $_ } | ForEach-Object { Join-Path $_ 'AIchatREVIT' }
    Test-That (-not ($pf | Where-Object { Test-Path $_ })) "$label nothing in Program Files"
}

$script:runNumber = 0
function Invoke-Setup([string[]]$extra, [string]$label) {
    $script:runNumber++
    $log = Join-Path $OutDir ("setup-{0:00}.log" -f $script:runNumber)
    $arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") + $extra
    Write-Log ">> setup $($arguments -join ' ')   ($label)"
    $process = Start-Process -FilePath $setupPath -ArgumentList $arguments -Wait -PassThru
    Write-Log "   exit code $($process.ExitCode)"
    return $process.ExitCode
}

# The uninstaller hands the work to a copy of itself in TEMP and returns early: wait until its own exe is gone.
function Wait-Gone([string]$path, [int]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    while ((Test-Path -LiteralPath $path) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 2 }
    Start-Sleep -Seconds 2
    return -not (Test-Path -LiteralPath $path)
}

function Invoke-Uninstall([hashtable]$areas, [string]$label) {
    $script:runNumber++
    $log = Join-Path $OutDir ("uninstall-{0:00}.log" -f $script:runNumber)
    $uninstaller = Join-Path $areas.App 'unins000.exe'
    if (-not (Test-Path -LiteralPath $uninstaller)) {
        Test-That $false "$label uninstaller exists ($uninstaller)"
        return
    }
    Write-Log ">> unins000.exe /VERYSILENT ($label)"
    $process = Start-Process -FilePath $uninstaller -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") -Wait -PassThru
    Write-Log "   exit code $($process.ExitCode)"
    Test-That ($process.ExitCode -eq 0) "$label uninstaller exit code 0"
    Test-That (Wait-Gone $uninstaller 180) "$label uninstaller finished (unins000.exe removed)"
}

function New-TextFile([string]$path, [string]$text) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path) | Out-Null
    Set-Content -LiteralPath $path -Value $text -Encoding utf8
}

$me = Get-Areas $env:APPDATA $env:LOCALAPPDATA
$hkcuKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$uninstallKeyName"
$work = Join-Path $env:RUNNER_TEMP ('aichat-installer-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Path $work | Out-Null
$ping = Join-Path $env:SystemRoot 'System32\PING.EXE'

$fakeRevitDir = Join-Path $env:ProgramFiles 'Autodesk\Revit 2026'
$autodeskDirExisted = Test-Path (Join-Path $env:ProgramFiles 'Autodesk')
$createdFakeRevit = $false
$fakeProcess = $null

try {
    Write-Log '== 0. Runner is clean'
    foreach ($version in $versions) { Test-NotInstalled $me $version '[0]' }
    Test-That (-not (Test-Path $hkcuKey)) '[0] no uninstall entry in HKCU yet'
    Test-That (-not (Test-Path $fakeRevitDir)) '[0] no Revit 2026 folder in Program Files (runner has no Revit)'

    Write-Log '== 1. No Revit found and no /REVIT: setup must stop without writing anything'
    $code = Invoke-Setup @() '[1]'
    Test-That ($code -ne 0) '[1] setup exit code is not 0'
    foreach ($version in $versions) { Test-NotInstalled $me $version '[1]' }
    Test-That (-not (Test-Path $hkcuKey)) '[1] no uninstall entry'
    Test-That (-not (Test-Path (Join-Path $me.App 'unins000.exe'))) '[1] no uninstaller'

    Write-Log '== 2. Revit is running: setup must stop without writing anything'
    $fakeRunning = Join-Path $work 'running\Revit.exe'
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $fakeRunning) | Out-Null
    Copy-Item -LiteralPath $ping -Destination $fakeRunning
    $fakeProcess = Start-Process -FilePath $fakeRunning -ArgumentList @('-n', '300', '127.0.0.1') -WindowStyle Hidden -PassThru
    Start-Sleep -Seconds 2
    Test-That (@(Get-Process -Name 'Revit' -ErrorAction SilentlyContinue).Count -gt 0) '[2] a process named Revit.exe is running'
    $code = Invoke-Setup @('/REVIT=2025') '[2]'
    Test-That ($code -ne 0) '[2] setup exit code is not 0 while Revit.exe runs'
    Test-NotInstalled $me '2025' '[2]'
    Stop-Process -Id $fakeProcess.Id -Force -ErrorAction SilentlyContinue
    $fakeProcess = $null
    Start-Sleep -Seconds 1

    Write-Log '== 3. Detection: fake Revit 2026 in Program Files, no /REVIT'
    New-Item -ItemType Directory -Force -Path $fakeRevitDir | Out-Null
    $createdFakeRevit = $true
    Copy-Item -LiteralPath $ping -Destination (Join-Path $fakeRevitDir 'Revit.exe')
    $code = Invoke-Setup @() '[3]'
    Test-That ($code -eq 0) '[3] setup exit code 0'
    Test-Installed $me '2026' '[3]'
    foreach ($version in @('2024', '2025', '2027')) { Test-NotInstalled $me $version '[3]' }
    Test-That (Test-Path $hkcuKey) '[3] uninstall entry in HKCU (Apps & features of this user)'
    Test-That (Test-Path (Join-Path $me.App 'unins000.exe')) '[3] uninstaller in %LocalAppData%\Programs\AIchatREVIT'
    Test-That (Test-Path (Join-Path $me.App 'HuongDan.txt')) '[3] user guide in %LocalAppData%\Programs\AIchatREVIT'
    Test-NoMachineWideTrace '[3]'
    Remove-Item -LiteralPath $fakeRevitDir -Recurse -Force
    if (-not $autodeskDirExisted) { Remove-Item -LiteralPath (Join-Path $env:ProgramFiles 'Autodesk') -Recurse -Force -ErrorAction SilentlyContinue }
    $createdFakeRevit = $false

    Write-Log '== 4. Install over it with /REVIT=2024,2025'
    $code = Invoke-Setup @('/REVIT=2024,2025') '[4]'
    Test-That ($code -eq 0) '[4] setup exit code 0'
    Test-Installed $me '2024' '[4]'
    Test-Installed $me '2025' '[4]'
    Test-Installed $me '2026' '[4] (kept from 3)'
    Test-NotInstalled $me '2027' '[4]'
    Test-NoMachineWideTrace '[4]'

    Write-Log '== 5. Reinstall keeps user files, repairs the add-in, removes the old-name manifest of this add-in only'
    $userFiles = @(
        (Join-Path $env:APPDATA 'AIchatREVIT\skills\skill-cua-toi\SKILL.md'),
        (Join-Path $env:LOCALAPPDATA 'AIchatREVIT\du-lieu-cua-khach.txt'),
        (Join-Path $me.Addins '2025\AIchatREVIT\skills\skill-tu-tao\SKILL.md'),
        (Join-Path $me.Addins '2025\AddinKhac.addin'),
        (Join-Path $me.Addins '2024\ClaudeREVIT.addin')
    )
    foreach ($file in $userFiles[0..3]) { New-TextFile $file 'user file - must survive reinstall and uninstall' }
    # Old test build of this add-in with another manifest name but a different AddInId: not ours, must be kept.
    New-TextFile $userFiles[4] '<RevitAddIns><AddIn Type="Application"><AddInId>11111111-2222-3333-4444-555555555555</AddInId></AddIn></RevitAddIns>'
    # Old test build of THIS add-in (same AddInId) under the old name: Revit would report a duplicate, setup removes it.
    $oldOwnManifest = Join-Path $me.Addins '2025\ClaudeREVIT.addin'
    New-TextFile $oldOwnManifest "<RevitAddIns><AddIn Type=`"Application`"><AddInId>$addInId</AddInId></AddIn></RevitAddIns>"
    $damaged = Join-Path $me.Addins '2025\AIchatREVIT\AIchatREVIT.Addin.dll'
    [System.IO.File]::WriteAllBytes($damaged, [byte[]](1, 2, 3))
    $code = Invoke-Setup @('/REVIT=2024,2025') '[5]'
    Test-That ($code -eq 0) '[5] setup exit code 0'
    foreach ($file in $userFiles) { Test-That (Test-Path -LiteralPath $file) "[5] kept: $file" }
    Test-That (-not (Test-Path -LiteralPath $oldOwnManifest)) '[5] old-name manifest with this AddInId removed'
    Test-Installed $me '2024' '[5]'
    Test-Installed $me '2025' '[5] (damaged dll replaced)'

    Write-Log '== 6. Uninstall'
    Invoke-Uninstall $me '[6]'
    foreach ($version in $versions) { Test-NotInstalled $me $version '[6]' }
    $left = @()
    foreach ($version in @('2024', '2025', '2026')) {
        foreach ($relative in @(Get-PackageFiles $version)) {
            $target = Join-Path (Join-Path $me.Addins $version) $relative
            if (Test-Path -LiteralPath $target) { $left += $target }
        }
    }
    Test-That ($left.Count -eq 0) "[6] every installed file removed (left: $($left -join ', '))"
    foreach ($file in $userFiles) { Test-That (Test-Path -LiteralPath $file) "[6] kept: $file" }
    Test-That (-not (Test-Path $hkcuKey)) '[6] uninstall entry removed'
    Test-NoMachineWideTrace '[6]'

    Write-Log '== 7. Install again after uninstall (/REVIT=2027), then uninstall'
    $code = Invoke-Setup @('/REVIT=2027') '[7]'
    Test-That ($code -eq 0) '[7] setup exit code 0'
    Test-Installed $me '2027' '[7]'
    Test-That (Test-Path $hkcuKey) '[7] uninstall entry in HKCU'
    Invoke-Uninstall $me '[7]'
    Test-NotInstalled $me '2027' '[7]'
    Test-That (-not (Test-Path $hkcuKey)) '[7] uninstall entry removed'
    foreach ($file in $userFiles) { Test-That (Test-Path -LiteralPath $file) "[7] kept: $file" }
}
finally {
    if ($null -ne $fakeProcess) { Stop-Process -Id $fakeProcess.Id -Force -ErrorAction SilentlyContinue }
    if ($createdFakeRevit) {
        Remove-Item -LiteralPath $fakeRevitDir -Recurse -Force -ErrorAction SilentlyContinue
        if (-not $autodeskDirExisted) { Remove-Item -LiteralPath (Join-Path $env:ProgramFiles 'Autodesk') -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

# --- 8. Standard (non-admin) user ---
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

# Start-Process -Credential hands the child a copy of this process's environment, so TEMP, TMP,
# USERPROFILE, APPDATA and LOCALAPPDATA would still point into the runner account's profile, which
# a standard user cannot read or write (Setup then stops with exit code 1: TEMP not writable, or
# "Failed to expand shell folder constant userappdata", because Windows expands the user's shell
# folders with %USERPROFILE% of the process). A user starting Setup from Explorer has their own
# environment, so give the child the temporary user's values, and put the runner's values back
# afterwards. $profileDir is empty only for the first, profile-creating start.
$script:userEnvNames = @('TEMP', 'TMP', 'USERPROFILE', 'APPDATA', 'LOCALAPPDATA', 'HOMEPATH', 'HOMEDRIVE', 'USERNAME')
function Start-AsUser([string]$file, [string[]]$arguments, $credential, [string]$workDir, [string]$tempDir, [string]$profileDir) {
    $saved = @{}
    foreach ($name in $script:userEnvNames) { $saved[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
    try {
        [Environment]::SetEnvironmentVariable('TEMP', $tempDir, 'Process')
        [Environment]::SetEnvironmentVariable('TMP', $tempDir, 'Process')
        [Environment]::SetEnvironmentVariable('USERNAME', $credential.UserName, 'Process')
        if ($profileDir) {
            [Environment]::SetEnvironmentVariable('USERPROFILE', $profileDir, 'Process')
            [Environment]::SetEnvironmentVariable('APPDATA', (Join-Path $profileDir 'AppData\Roaming'), 'Process')
            [Environment]::SetEnvironmentVariable('LOCALAPPDATA', (Join-Path $profileDir 'AppData\Local'), 'Process')
            [Environment]::SetEnvironmentVariable('HOMEDRIVE', $profileDir.Substring(0, 2), 'Process')
            [Environment]::SetEnvironmentVariable('HOMEPATH', $profileDir.Substring(2), 'Process')
        }
        return Start-Process -FilePath $file -ArgumentList $arguments -Credential $credential -LoadUserProfile -WorkingDirectory $workDir -Wait -PassThru
    }
    finally {
        foreach ($name in $script:userEnvNames) { [Environment]::SetEnvironmentVariable($name, $saved[$name], 'Process') }
    }
}

function Show-LogTail([string]$path) {
    if (Test-Path -LiteralPath $path) {
        Write-Log "   last lines of $(Split-Path -Leaf $path):"
        Get-Content -LiteralPath $path -Tail 25 | ForEach-Object { Write-Log "     $_" }
    }
    else {
        Write-Log "   no log was written at $path"
    }
}

if ($StandardUser) {
    Write-Log '== 8. Temporary standard user (not an administrator): install /REVIT=2025, then uninstall'
    $suffix = [guid]::NewGuid().ToString('N').Substring(0, 8)
    $user = 'cri' + $suffix                     # 11 chars, random: never an existing account
    $password = 'Aa1!' + ([guid]::NewGuid().ToString('N').Substring(0, 10))
    Write-Host "::add-mask::$password"
    $shared = Join-Path $env:SystemDrive ('criwork-' + $suffix)
    $userCreated = $false
    $sid = $null
    $log = $null
    $uninstallLog = $null
    try {
        New-Item -ItemType Directory -Path $shared | Out-Null
        Copy-Item -LiteralPath $setupPath -Destination (Join-Path $shared 'setup.exe')
        $null = Invoke-Quiet 'icacls' @($shared, '/grant', '*S-1-5-32-545:(OI)(CI)M', '/T', '/Q')   # BUILTIN\Users: modify

        if ((Invoke-Quiet 'net' @('user', $user)) -eq 0) { throw "a local account named $user already exists; leaving it alone" }
        $code = Invoke-Quiet 'net' @('user', $user, $password, '/add')
        if ($code -ne 0) { throw "net user /add failed ($code)" }
        $userCreated = $true
        $sid = (New-Object System.Security.Principal.NTAccount($user)).Translate([System.Security.Principal.SecurityIdentifier]).Value
        $admins = (New-Object System.Security.Principal.SecurityIdentifier('S-1-5-32-544')).Translate([System.Security.Principal.NTAccount]).Value.Split('\')[-1]
        $adminMembers = (& net localgroup $admins) -join "`n"
        Test-That (-not ($adminMembers -match "(?im)^$user$")) "[8] $user is not in the Administrators group"

        $secure = ConvertTo-SecureString $password -AsPlainText -Force
        $credential = New-Object System.Management.Automation.PSCredential($user, $secure)
        $userTemp = Join-Path $shared 'tmp'
        New-Item -ItemType Directory -Force -Path $userTemp | Out-Null   # inherits BUILTIN\Users: modify
        $log = Join-Path $shared 'setup-standard-user.log'
        $uninstallLog = Join-Path $shared 'uninstall-standard-user.log'
        # First start only creates the user's profile, so its real path is known for the next starts.
        $cmd = Join-Path $env:SystemRoot 'System32\cmd.exe'
        $null = Start-AsUser $cmd @('/c', 'exit 0') $credential $shared $userTemp ''
        $profilePath = (Get-CimInstance -ClassName Win32_UserProfile -Filter "SID='$sid'").LocalPath
        Test-That ([bool]$profilePath) "[8] profile of $user found"
        if ($profilePath) {
            $process = Start-AsUser (Join-Path $shared 'setup.exe') @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/REVIT=2025', "/LOG=`"$log`"") $credential $shared $userTemp $profilePath
            Write-Log "   setup as $user exit code $($process.ExitCode)"
            Test-That ($process.ExitCode -eq 0) '[8] setup as a standard user exit code 0 (no elevation asked)'
            if ($process.ExitCode -ne 0) { Show-LogTail $log }

            $areas = Get-Areas (Join-Path $profilePath 'AppData\Roaming') (Join-Path $profilePath 'AppData\Local')
            Test-Installed $areas '2025' '[8]'
            Test-That (Test-Path (Join-Path $areas.App 'unins000.exe')) '[8] uninstaller in the user''s %LocalAppData%\Programs\AIchatREVIT'
            Test-NoMachineWideTrace '[8]'

            $uninstaller = Join-Path $areas.App 'unins000.exe'
            if (Test-Path -LiteralPath $uninstaller) {
                $process = Start-AsUser $uninstaller @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$uninstallLog`"") $credential $shared $userTemp $profilePath
                Write-Log "   uninstall as $user exit code $($process.ExitCode)"
                Test-That ($process.ExitCode -eq 0) '[8] uninstall as a standard user exit code 0'
                Test-That (Wait-Gone $uninstaller 180) '[8] uninstaller finished'
                if ($process.ExitCode -ne 0) { Show-LogTail $uninstallLog }
                Test-NotInstalled $areas '2025' '[8]'
            }
        }
    }
    catch {
        Test-That $false "[8] could not run as a standard user: $($_.Exception.Message)"
    }
    finally {
        foreach ($kept in @($log, $uninstallLog)) {
            if ($kept -and (Test-Path -LiteralPath $kept)) { Copy-Item -LiteralPath $kept -Destination $OutDir -ErrorAction SilentlyContinue }
        }
        # Delete only what this run created, even after an error.
        if ($userCreated) {
            $code = Invoke-Quiet 'net' @('user', $user, '/delete')
            if ($code -ne 0) { Write-Log "WARNING: could not delete the temporary account (exit code $code)." }
            if ($sid) { Get-CimInstance -ClassName Win32_UserProfile -Filter "SID='$sid'" | Remove-CimInstance -ErrorAction SilentlyContinue }
        }
        Remove-Item -LiteralPath $shared -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
if ($failures.Count -gt 0) {
    Write-Log "RESULT: $($failures.Count) check(s) failed."
    exit 1
}
Write-Log 'RESULT: all checks passed.'
exit 0
