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
    1. no Revit found, no /REVIT        -> setup stops (exit code 7), nothing written;
    1b. /REVIT with an unsupported version (2023) -> setup stops (exit code 7), nothing written;
    2. "Revit" running                  -> setup stops (exit code 7), nothing written;
    3. fake Revit 2026 in Program Files -> only 2026 installed, files identical to out/Revit2026; uninstall entry in
       HKCU with the right name, version, publisher and uninstaller path;
    4. /REVIT=2024,2025 (over 3)        -> 2024 and 2025 identical to out/, 2026 (already there) updated too;
    4. also: the sample drawing skills (label Default, stage 5) are installed in every chosen version, in
       Addins\<version>\AIchatREVIT\skills\<name>\SKILL.md, identical to out/;
    5. user files (skills, data, other add-ins, a fake Claude Code) + damaged dll + old-name manifest, reinstall ->
       user files kept, dll repaired, old manifest of this add-in removed, manifest of another add-in kept. The data
       of stages 4 and 5 is kept too: You skills (%AppData%\AIchatREVIT\skills), Admin skills (skills-admin), the
       skill settings and backups, the first-run answer (%LocalAppData%\AIchatREVIT\settings\first-run.json) and the
       command log (logs\commands.log), the chat history (history\, settings\chat-history.json) and the view-image
       consent (settings\view-images.json), and the exported files of M2 (Documents\AIchatREVIT\Xuat\..., also a
       file the customer put there by hand). A sample skill edited or deleted in the add-in folder is put back;
    5b. uninstall while "Revit" runs    -> uninstall refused, nothing removed;
    6. uninstall                        -> every installed file gone (sample skills too), user files and the data of
       stages 4 and 5 kept, no leftover file or empty folder, uninstall entry gone;
    7. reinstall /REVIT=2027, uninstall -> works again after an uninstall;
    8. (-StandardUser) the same install / uninstall as a temporary local user who is NOT an administrator (checked on
       the user's own token), whose name has a space and a Vietnamese letter (profile path not ASCII);
    9. upgrade: an older build (same .iss compiled with AppVersion 0.0.1, the number of the previous installers, an extra file, other dll bytes) installed for
       2024 and 2025, then this installer with /REVIT=2025 only -> both versions updated, one uninstall entry with the
       new version; uninstall removes everything, the old-only file too;
   10. (not with -NoDevice) the same .iss compiled with /DNeedKey and a FAKE key helper (tests/AIchatREVIT.FakeSetupKey): silent
       first install without /KEYCAI or with a wrong key -> exit code 7, nothing written; right key -> installed; install over it
       -> the helper is not run;
   11. (not with -NoDevice) the real helper starts and answers its local question: NOT_CONNECTED for this (not connected)
       build, NEED_KEY with -OfficialBuild.
  Everywhere: no uninstall entry in HKLM, nothing in Program Files.

  -OfficialBuild (ci.yml passes it on refs/heads/main only; this script never guesses). The installer of the official build
  has the key step and a helper CONNECTED to the owner's real management server, and a build machine must never reach that
  server (no key request, no email, no row in the owner's Sheet). So:
    - scenarios 1-9 and 8 use the same .iss compiled again here WITHOUT the key step (same PackageRoot, same version);
    - the official file itself only gets 0b: a silent first install without /KEYCAI (exit code 7, nothing written, the
      helper is asked the local question only, which makes no network call);
    - scenario 11 runs the packed helper (PackageRoot/setup-key, the folder build.ps1 packs) with the local question only.
  Forgetting the switch on main turns the run red (scenario 3 stops with exit code 7, scenario 11 answers NEED_KEY).
  As a second lock, while the script runs the two Google Apps Script host names point to this machine in the hosts file.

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
    [switch]$StandardUser,
    [switch]$NoDevice,
    [switch]$OfficialBuild,
    [string]$Iscc = ''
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
[xml]$buildProps = Get-Content -Raw -LiteralPath (Join-Path $repo 'Directory.Build.props')
$appVersion = $buildProps.SelectSingleNode('/Project/PropertyGroup/Version').InnerText.Trim()
Write-Log "Installer: $setupPath (version $appVersion, official build: $([bool]$OfficialBuild))"
if ($OfficialBuild -and $NoDevice) { throw 'The official build has no trial installer: -OfficialBuild cannot be combined with -NoDevice' }
$isccPath = if ($Iscc) { $Iscc } else { Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe' }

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

# Nothing at all written by a setup that had to stop.
function Test-NothingWritten([string]$label) {
    foreach ($version in $versions) { Test-NotInstalled $me $version $label }
    Test-That (-not (Test-Path $hkcuKey)) "$label no uninstall entry"
    Test-That (-not (Test-Path -LiteralPath $me.App)) "$label no %LocalAppData%\Programs\AIchatREVIT folder"
}

# The entry of this user's Apps & features: name, version, publisher, and an uninstaller inside the user's own profile.
function Test-UninstallEntry([hashtable]$areas, [string]$version, [string]$label) {
    $entry = Get-ItemProperty -Path $hkcuKey -ErrorAction SilentlyContinue
    if ($null -eq $entry) { Test-That $false "$label uninstall entry readable"; return }
    Write-Log "   entry: DisplayName='$($entry.DisplayName)', DisplayVersion='$($entry.DisplayVersion)', Publisher='$($entry.Publisher)', UninstallString=$($entry.UninstallString)"
    Test-That ($entry.DisplayName -like 'AIchatREVIT*') "$label entry name starts with AIchatREVIT"
    Test-That ($entry.DisplayVersion -eq $version) "$label entry version is $version"
    Test-That ($entry.Publisher -eq 'AIchatREVIT') "$label entry publisher is AIchatREVIT"
    Test-That (($entry.UninstallString -as [string]).Contains($areas.App)) "$label entry uninstaller is in %LocalAppData%\Programs\AIchatREVIT"
}

# Inno Setup writes its install mode at the top of the log: it must never be the administrative (all users) mode.
# The version the installer reports (CLAUDE.md, "so phien ban va bo cai bao phien ban"): the setup log carries the version, the build date
# (dd/MM/yyyy) and the version found installed before ('' when none).
function Test-LogVersion([string]$logPath, [string]$before, [string]$label) {
    $text = if (Test-Path -LiteralPath $logPath) { Get-Content -LiteralPath $logPath -Raw } else { '' }
    $pattern = 'Installer version ' + [regex]::Escape($appVersion) + ', build date \d{2}/\d{2}/\d{4}, installed before: ' + [regex]::Escape($before) + '\r?\n'
    Test-That ($text -match $pattern) "$label setup log reports version $appVersion and the build date (installed before: '$before')"
}

# A silent first install of an installer with the key step, without /KEYCAI. Exit code 7 alone proves nothing (a broken
# helper stops setup with 7 too): the log must show that the helper answered NEED_KEY and that setup stopped for the missing
# /KEYCAI. Only the local question may be asked: it makes no network call (SetupKeyFlow.CheckLocal).
function Test-SilentFirstInstallWithoutKey([string]$label) {
    $code = Invoke-Setup @('/REVIT=2024') $label
    Test-That ($code -eq 7) "$label silent first install without /KEYCAI: exit code 7"
    Test-NothingWritten $label
    $log = Join-Path $OutDir ('setup-{0:00}.log' -f $script:runNumber)
    $text = if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Raw } else { '' }
    Test-That ($text -match 'Install key check: local = NEED_KEY') "$label setup log: the helper ran and answered NEED_KEY"
    Test-That ($text -match 'Silent first install without /KEYCAI') "$label setup log: stopped because /KEYCAI is missing"
    Test-That (([regex]::Matches($text, 'Install key check: ')).Count -eq 1) "$label setup log: only the local question was asked"
}

function Test-LogNotAdmin([string]$log, [string]$label) {
    if (-not (Test-Path -LiteralPath $log)) { Test-That $false "$label setup log exists ($log)"; return }
    $lines = @(Get-Content -LiteralPath $log | Where-Object { $_ -match '(?i)privileges|install mode' })
    $lines | ForEach-Object { Write-Log "   log: $_" }
    Test-That (-not ($lines | Where-Object { $_ -match '(?i)administrative install mode:\s*yes' })) "$label setup log: not in administrative install mode"
}

# After an uninstall nothing of the add-in may stay: every file left under Addins is a user file, every folder left
# leads to a user file (no empty folder), and the installer's own folder is gone.
function Test-NoLeftovers([hashtable]$areas, [string[]]$keep, [string]$label) {
    $kept = @($keep | Where-Object { $_.StartsWith($areas.Addins + '\', [System.StringComparison]::OrdinalIgnoreCase) })
    $files = @()
    $dirs = @()
    if (Test-Path -LiteralPath $areas.Addins) {
        $files = @(Get-ChildItem -LiteralPath $areas.Addins -Recurse -File -Force | ForEach-Object { $_.FullName } | Where-Object { $kept -notcontains $_ })
        $dirs = @(Get-ChildItem -LiteralPath $areas.Addins -Recurse -Directory -Force | ForEach-Object { $_.FullName } | Where-Object {
                $dir = $_ + '\'
                -not ($kept | Where-Object { $_.StartsWith($dir, [System.StringComparison]::OrdinalIgnoreCase) })
            })
    }
    Test-That ($files.Count -eq 0) "$label no leftover file under Addins (left: $($files -join ', '))"
    Test-That ($dirs.Count -eq 0) "$label no leftover empty folder under Addins (left: $($dirs -join ', '))"
    # The uninstaller removes its own folder last, right after its own exe: give it a moment.
    $deadline = (Get-Date).AddSeconds(30)
    while ((Test-Path -LiteralPath $areas.App) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 2 }
    Test-That (-not (Test-Path -LiteralPath $areas.App)) "$label %LocalAppData%\Programs\AIchatREVIT removed"
}

# Wait until no second-phase uninstaller (a copy named _iu*.tmp in TEMP) is running any more.
function Wait-UninstallerDone([int]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    do {
        Start-Sleep -Seconds 2
        $running = @(Get-CimInstance -ClassName Win32_Process -Filter "Name LIKE '[_]iu%'" -ErrorAction SilentlyContinue)
    } while ($running.Count -gt 0 -and (Get-Date) -lt $deadline)
    Start-Sleep -Seconds 2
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

# Sample skills (label Default) the build put in out/Revit<version>/AIchatREVIT/skills: folder names.
function Get-SampleSkills([string]$version) {
    $dir = Join-Path $PackageRoot "Revit$version\AIchatREVIT\skills"
    if (-not (Test-Path -LiteralPath $dir)) { return @() }
    return @(Get-ChildItem -LiteralPath $dir -Directory | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'SKILL.md') } | ForEach-Object { $_.Name })
}

function Test-SampleSkills([hashtable]$areas, [string]$version, [string]$label) {
    $names = Get-SampleSkills $version
    $same = 0
    foreach ($name in $names) {
        $source = Join-Path $PackageRoot "Revit$version\AIchatREVIT\skills\$name\SKILL.md"
        $target = Join-Path $areas.Addins "$version\AIchatREVIT\skills\$name\SKILL.md"
        if ((Test-Path -LiteralPath $target) -and ((Get-FileHash -LiteralPath $source).Hash -eq (Get-FileHash -LiteralPath $target).Hash)) { $same++ }
    }
    Test-That (($names.Count -gt 0) -and ($same -eq $names.Count)) "$label Revit ${version}: $($names.Count) sample skills (label Default) installed and identical ($same ok)"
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
$fakeRunning = Join-Path $work 'running\Revit.exe'
$createdClaudeFiles = New-Object System.Collections.Generic.List[string]
$autodeskDirExisted = Test-Path (Join-Path $env:ProgramFiles 'Autodesk')
$createdFakeRevit = $false
$fakeProcess = $null

# --- Second lock: this machine cannot reach a Google Apps Script web app while the test runs (see .DESCRIPTION). ---
# The outer try / finally covers everything up to the result, scenario 8 included (its body is not indented again).
# Latin1 keeps every byte of the file; the finally takes out exactly the text appended here.
$hostsPath = Join-Path $env:SystemRoot 'System32\drivers\etc\hosts'
$blockedHosts = @('script.google.com', 'script.googleusercontent.com')
$hostsBlock = "`r`n" + (($blockedHosts | ForEach-Object { "127.0.0.1 $_ # aichat-installer-test`r`n::1 $_ # aichat-installer-test" }) -join "`r`n") + "`r`n"
$latin1 = [System.Text.Encoding]::GetEncoding(28591)
try {
[System.IO.File]::AppendAllText($hostsPath, $hostsBlock, $latin1)
& ipconfig /flushdns | Out-Null
foreach ($name in $blockedHosts) {
    $outside = @([System.Net.Dns]::GetHostAddresses($name) | Where-Object { -not [System.Net.IPAddress]::IsLoopback($_) })
    if ($outside.Count -gt 0) { throw "hosts file: $name still resolves outside this machine; nothing was installed" }
    Write-Log "Blocked: $name resolves to this machine only"
}

try {
    if ($OfficialBuild) {
        Write-Log '== Official build: compile the same installer without the key step for scenarios 1-9 and 8'
        $plainOut = Join-Path $work 'setup-plain'
        $isccOutput = & $isccPath '/Qp' "/DAppVersion=$appVersion" "/DBuildDate=$((Get-Date).ToString('dd/MM/yyyy', [System.Globalization.CultureInfo]::InvariantCulture))" "/DOutRoot=$PackageRoot" "/O$plainOut" (Join-Path $repo 'installer/AIchatREVIT.iss') 2>&1
        if ($LASTEXITCODE -ne 0) {
            $isccOutput | Select-Object -Last 20 | ForEach-Object { Write-Log "     $_" }
            throw "installer without the key step did not compile (ISCC exit code $LASTEXITCODE)"
        }
        $officialSetupPath = $setupPath
        $setupPath = Join-Path $plainOut "AIchatREVIT-Setup-$appVersion.exe"
        if (-not (Test-Path -LiteralPath $setupPath)) { throw "installer without the key step not found: $setupPath" }
    }

    Write-Log '== 0. Runner is clean'
    foreach ($version in $versions) { Test-NotInstalled $me $version '[0]' }
    Test-That (-not (Test-Path $hkcuKey)) '[0] no uninstall entry in HKCU yet'
    Test-That (-not (Test-Path $fakeRevitDir)) '[0] no Revit 2026 folder in Program Files (runner has no Revit)'

    if ($OfficialBuild) {
        Write-Log '== 0b. The official file (key step, connected helper): silent first install without /KEYCAI'
        $plainSetup = $setupPath
        $setupPath = $officialSetupPath
        try { Test-SilentFirstInstallWithoutKey '[0b]' }
        finally { $setupPath = $plainSetup }
    }

    Write-Log '== 1. No Revit found and no /REVIT: setup must stop without writing anything'
    $code = Invoke-Setup @() '[1]'
    Test-That ($code -eq 7) '[1] setup exit code 7 (stopped at "Preparing to install", not a crash)'
    Test-NothingWritten '[1]'

    Write-Log '== 1b. /REVIT with a version this add-in does not support: setup must stop without writing anything'
    $code = Invoke-Setup @('/REVIT=2023,2025') '[1b]'
    Test-That ($code -eq 7) '[1b] setup exit code 7 for /REVIT=2023,2025'
    Test-NothingWritten '[1b]'

    Write-Log '== 2. Revit is running: setup must stop without writing anything'
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $fakeRunning) | Out-Null
    Copy-Item -LiteralPath $ping -Destination $fakeRunning
    $fakeProcess = Start-Process -FilePath $fakeRunning -ArgumentList @('-n', '300', '127.0.0.1') -WindowStyle Hidden -PassThru
    Start-Sleep -Seconds 2
    Test-That (@(Get-Process -Name 'Revit' -ErrorAction SilentlyContinue).Count -gt 0) '[2] a process named Revit.exe is running'
    $code = Invoke-Setup @('/REVIT=2025') '[2]'
    Test-That ($code -eq 7) '[2] setup exit code 7 while Revit.exe runs'
    Test-NothingWritten '[2]'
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
    Test-UninstallEntry $me $appVersion '[3]'
    Test-LogNotAdmin (Join-Path $OutDir ('setup-{0:00}.log' -f $script:runNumber)) '[3]'
    Test-LogVersion (Join-Path $OutDir ('setup-{0:00}.log' -f $script:runNumber)) '' '[3]'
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
    Test-Installed $me '2026' '[4] (already installed in 3, so updated too)'
    foreach ($version in @('2024', '2025', '2026')) { Test-SampleSkills $me $version '[4]' }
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
    # A stand-in for Claude Code and its settings (only where nothing exists yet; deleted again at the end).
    foreach ($file in @((Join-Path $env:USERPROFILE '.local\bin\claude.exe'), (Join-Path $env:USERPROFILE '.claude\settings.json'))) {
        if (-not (Test-Path -LiteralPath $file)) {
            New-TextFile $file 'stand-in for Claude Code - the installer must never touch it'
            $createdClaudeFiles.Add($file)
            $userFiles += $file
        }
    }
    # Old test build of this add-in with another manifest name but a different AddInId: not ours, must be kept.
    New-TextFile $userFiles[4] '<RevitAddIns><AddIn Type="Application"><AddInId>11111111-2222-3333-4444-555555555555</AddInId></AddIn></RevitAddIns>'
    # Old test build of THIS add-in (same AddInId) under the old name: Revit would report a duplicate, setup removes it.
    $oldOwnManifest = Join-Path $me.Addins '2025\ClaudeREVIT.addin'
    New-TextFile $oldOwnManifest "<RevitAddIns><AddIn Type=`"Application`"><AddInId>$addInId</AddInId></AddIn></RevitAddIns>"
    $damaged = Join-Path $me.Addins '2025\AIchatREVIT\AIchatREVIT.Addin.dll'
    [System.IO.File]::WriteAllBytes($damaged, [byte[]](1, 2, 3))
    # Data of stages 4 and 5 (the add-in writes these; the installer must never touch them): You and Admin skills,
    # skill settings and backups, the first-run answer, the command log. Byte content is checked after each step.
    # Device management (level 1): the signed device state (reinstall must not ask for activation again) and the small
    # file the uninstaller reads to report "uninstalled". Here bao-go.txt has no valid machine code / link, so the
    # uninstaller must skip the report (no network call from CI) and say so in its log.
    # Upgrade round 3 (merge step G3): the chat history per project file (history\<code>.json) and its on/off switch
    # (settings\chat-history.json) of N7, and the view-image consent (settings\view-images.json) of N6, are kept too.
    $xuatRoot = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'AIchatREVIT\Xuat'
    $xuatExisted = Test-Path -LiteralPath $xuatRoot
    $dataFiles = @(
        (Join-Path $env:APPDATA 'AIchatREVIT\skills\cach-ve-cua-toi\SKILL.md'),
        (Join-Path $env:APPDATA 'AIchatREVIT\skills-admin\skill-admin-gan\SKILL.md'),
        (Join-Path $env:APPDATA 'AIchatREVIT\skills-settings.json'),
        (Join-Path $env:APPDATA 'AIchatREVIT\skills-backup\cach-ve-cua-toi\SKILL.md'),
        # Projects of the add-in and the shop data of a project (sheet list, submission register): never touched.
        (Join-Path $env:APPDATA 'AIchatREVIT\projects\projects.json'),
        (Join-Path $env:APPDATA 'AIchatREVIT\projects\shop\0123456789abcdef0123456789abcdef.json'),
        (Join-Path $env:APPDATA 'AIchatREVIT\projects\shop\0123456789abcdef0123456789abcdef.json.bak'),
        (Join-Path $env:LOCALAPPDATA 'AIchatREVIT\settings\first-run.json'),
        (Join-Path $env:LOCALAPPDATA 'AIchatREVIT\logs\commands.log'),
        (Join-Path $env:LOCALAPPDATA 'AIchatREVIT\thiet-bi\trang-thai.json'),
        (Join-Path $env:LOCALAPPDATA 'AIchatREVIT\thiet-bi\bao-go.txt'),
        (Join-Path $env:LOCALAPPDATA 'AIchatREVIT\history\0123456789abcdef0123456789abcdef.json'),
        (Join-Path $env:LOCALAPPDATA 'AIchatREVIT\settings\chat-history.json'),
        (Join-Path $env:LOCALAPPDATA 'AIchatREVIT\settings\view-images.json'),
        # Upgrade round 2 (merge step MG): exported files (M2) and a customer's own file in the export folder: never removed.
        (Join-Path $xuatRoot 'Du-an-thu\2026-12-10_080000\ban-ve.pdf'),
        (Join-Path $xuatRoot 'Du-an-thu\2026-12-10_080000\bang-thong-ke.xlsx'),
        (Join-Path $xuatRoot 'ghi-chu-cua-khach.txt')
    )
    $dataHashes = @{}
    foreach ($file in $dataFiles) {
        New-TextFile $file ('data of the add-in - must survive reinstall and uninstall: ' + (Split-Path -Leaf $file))
        $dataHashes[$file] = (Get-FileHash -LiteralPath $file).Hash
    }
    $userFiles += $dataFiles
    # A sample skill edited in place and another deleted: reinstall puts the shipped version back.
    $sampleNames = Get-SampleSkills '2024'
    Test-That ($sampleNames.Count -gt 0) "[5] out/Revit2024 has sample skills ($($sampleNames -join ', '))"
    if ($sampleNames.Count -gt 0) {
        Add-Content -LiteralPath (Join-Path $me.Addins "2024\AIchatREVIT\skills\$($sampleNames[0])\SKILL.md") -Value 'edited in place' -Encoding ascii
        Remove-Item -LiteralPath (Join-Path $me.Addins "2025\AIchatREVIT\skills\$($sampleNames[-1])") -Recurse -Force
    }
    $code = Invoke-Setup @('/REVIT=2024,2025') '[5]'
    Test-That ($code -eq 0) '[5] setup exit code 0'
    foreach ($file in $userFiles) { Test-That (Test-Path -LiteralPath $file) "[5] kept: $file" }
    foreach ($file in $dataFiles) { Test-That ((Test-Path -LiteralPath $file) -and ((Get-FileHash -LiteralPath $file).Hash -eq $dataHashes[$file])) "[5] unchanged: $file" }
    Test-SampleSkills $me '2024' '[5] (edited sample skill put back)'
    Test-SampleSkills $me '2025' '[5] (deleted sample skill put back)'
    Test-That (-not (Test-Path -LiteralPath $oldOwnManifest)) '[5] old-name manifest with this AddInId removed'
    Test-Installed $me '2024' '[5]'
    Test-Installed $me '2025' '[5] (damaged dll replaced)'

    Write-Log '== 5b. Uninstall while Revit is running: refused, nothing removed'
    $fakeProcess = Start-Process -FilePath $fakeRunning -ArgumentList @('-n', '300', '127.0.0.1') -WindowStyle Hidden -PassThru
    Start-Sleep -Seconds 2
    $script:runNumber++
    $refusedLog = Join-Path $OutDir ("uninstall-{0:00}.log" -f $script:runNumber)
    $process = Start-Process -FilePath (Join-Path $me.App 'unins000.exe') -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$refusedLog`"") -Wait -PassThru
    Write-Log "   exit code $($process.ExitCode)"
    Wait-UninstallerDone 120
    Test-That (Test-Path -LiteralPath (Join-Path $me.App 'unins000.exe')) '[5b] uninstaller still there'
    Test-That (Test-Path $hkcuKey) '[5b] uninstall entry still there'
    Test-Installed $me '2024' '[5b]'
    Test-Installed $me '2025' '[5b]'
    Stop-Process -Id $fakeProcess.Id -Force -ErrorAction SilentlyContinue
    $fakeProcess = $null
    Start-Sleep -Seconds 1

    Write-Log '== 6. Uninstall'
    Invoke-Uninstall $me '[6]'
    $uninstallLog = Join-Path $OutDir ("uninstall-{0:00}.log" -f $script:runNumber)
    if ($NoDevice) {
        # Trial installer (compiled with /DNoDevice=1): the uninstaller must not even try to report to the management server.
        Test-That (-not ((Test-Path -LiteralPath $uninstallLog) -and ((Get-Content -LiteralPath $uninstallLog -Raw) -match 'Uninstall report'))) '[6] trial installer: no uninstall report step at all'
    }
    else {
        Test-That ((Test-Path -LiteralPath $uninstallLog) -and ((Get-Content -LiteralPath $uninstallLog -Raw) -match 'Uninstall report skipped')) '[6] uninstall report skipped for an invalid bao-go.txt (no network call)'
    }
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
    foreach ($file in $dataFiles) { Test-That ((Test-Path -LiteralPath $file) -and ((Get-FileHash -LiteralPath $file).Hash -eq $dataHashes[$file])) "[6] unchanged: $file" }
    Test-That ((Test-Path -LiteralPath (Join-Path $xuatRoot 'Du-an-thu\2026-12-10_080000')) -and (Test-Path -LiteralPath (Join-Path $xuatRoot 'ghi-chu-cua-khach.txt'))) '[6] Documents\AIchatREVIT\Xuat and the customer file in it kept'
    foreach ($version in @('2024', '2026')) {
        Test-That (-not (Test-Path -LiteralPath (Join-Path $me.Addins "$version\AIchatREVIT\skills"))) "[6] Revit ${version}: sample skills removed with the add-in"
    }
    Test-That (-not (Test-Path $hkcuKey)) '[6] uninstall entry removed'
    Test-NoMachineWideTrace '[6]'
    Test-NoLeftovers $me $userFiles '[6]'

    Write-Log '== 7. Install again after uninstall (/REVIT=2027), then uninstall'
    $code = Invoke-Setup @('/REVIT=2027') '[7]'
    Test-That ($code -eq 0) '[7] setup exit code 0'
    Test-Installed $me '2027' '[7]'
    Test-SampleSkills $me '2027' '[7]'
    Test-That (Test-Path $hkcuKey) '[7] uninstall entry in HKCU'
    Invoke-Uninstall $me '[7]'
    Test-NotInstalled $me '2027' '[7]'
    Test-That (-not (Test-Path $hkcuKey)) '[7] uninstall entry removed'
    foreach ($file in $userFiles) { Test-That (Test-Path -LiteralPath $file) "[7] kept: $file" }
    foreach ($file in $dataFiles) { Test-That ((Get-FileHash -LiteralPath $file).Hash -eq $dataHashes[$file]) "[7] unchanged: $file" }
    Test-NoLeftovers $me $userFiles '[7]'

    Write-Log '== 9. Upgrade from an older build: old 0.0.1 for 2024 + 2025, then this installer with /REVIT=2025 only'
    Test-That (Test-Path -LiteralPath $isccPath) "[9] ISCC.exe found ($isccPath)"
    if (Test-Path -LiteralPath $isccPath) {
        $oldOut = Join-Path $work 'out-old'
        foreach ($version in $versions) { Copy-Item -LiteralPath (Join-Path $PackageRoot "Revit$version") -Destination (Join-Path $oldOut "Revit$version") -Recurse }
        # The old build had a file the new one dropped, and other bytes in the add-in dll.
        $oldOnly = Join-Path $me.Addins '2025\AIchatREVIT\ChiCoOBanCu.dll'
        New-TextFile (Join-Path $oldOut 'Revit2025\AIchatREVIT\ChiCoOBanCu.dll') 'file of the old build only'
        foreach ($version in @('2024', '2025')) {
            Add-Content -LiteralPath (Join-Path $oldOut "Revit$version\AIchatREVIT\AIchatREVIT.Addin.dll") -Value 'old build' -Encoding ascii
        }
        $oldDir = Join-Path $work 'setup-old'
        $isccOutput = & $isccPath '/Qp' '/DAppVersion=0.0.1' '/DBuildDate=01/12/2026' "/DOutRoot=$oldOut" "/O$oldDir" (Join-Path $repo 'installer/AIchatREVIT.iss') 2>&1
        $isccCode = $LASTEXITCODE
        Test-That ($isccCode -eq 0) "[9] older installer compiled (ISCC exit code $isccCode)"
        if ($isccCode -ne 0) { $isccOutput | Select-Object -Last 20 | ForEach-Object { Write-Log "     $_" } }
        $oldSetup = Join-Path $oldDir 'AIchatREVIT-Setup-0.0.1.exe'
        if (Test-Path -LiteralPath $oldSetup) {
            $script:runNumber++
            $log = Join-Path $OutDir ("setup-{0:00}.log" -f $script:runNumber)
            $process = Start-Process -FilePath $oldSetup -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"", '/REVIT=2024,2025') -Wait -PassThru
            Write-Log ">> old setup /REVIT=2024,2025 exit code $($process.ExitCode)"
            Test-That ($process.ExitCode -eq 0) '[9] old setup exit code 0'
            Test-That ((Get-ItemProperty -Path $hkcuKey -ErrorAction SilentlyContinue).DisplayVersion -eq '0.0.1') '[9] Apps & features shows 0.0.1 after the old setup'
            Test-That (Test-Path -LiteralPath $oldOnly) '[9] old-only file installed by the old setup'

            $code = Invoke-Setup @('/REVIT=2025') '[9]'
            Test-That ($code -eq 0) '[9] new setup exit code 0'
            Test-LogVersion (Join-Path $OutDir ('setup-{0:00}.log' -f $script:runNumber)) '0.0.1' '[9]'
            Test-Installed $me '2025' '[9]'
            Test-Installed $me '2024' '[9] (not in /REVIT but already installed, so updated too)'
            Test-NotInstalled $me '2026' '[9]'
            Test-NotInstalled $me '2027' '[9]'
            Test-UninstallEntry $me $appVersion '[9]'
            $entries = @(Get-ChildItem 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall' | Where-Object { ($_.GetValue('DisplayName') -as [string]) -like 'AIchatREVIT*' })
            Test-That ($entries.Count -eq 1) "[9] exactly one AIchatREVIT entry in Apps & features (found $($entries.Count))"
            Write-Log "   note: old-only file still present after the upgrade: $(Test-Path -LiteralPath $oldOnly) (removed at uninstall)"

            Invoke-Uninstall $me '[9]'
            foreach ($version in $versions) { Test-NotInstalled $me $version '[9]' }
            Test-That (-not (Test-Path -LiteralPath $oldOnly)) '[9] old-only file removed by the uninstall'
            Test-That (-not (Test-Path $hkcuKey)) '[9] uninstall entry removed'
            foreach ($file in $userFiles) { Test-That (Test-Path -LiteralPath $file) "[9] kept: $file" }
            Test-NoLeftovers $me $userFiles '[9]'
        }
    }

    if (-not $NoDevice) {
        Write-Log '== 10. Installer with the key step (/DNeedKey, FAKE helper from tests/): first install needs a key'
        & dotnet build (Join-Path $repo 'tests/AIchatREVIT.FakeSetupKey/AIchatREVIT.FakeSetupKey.csproj') -c Release -nologo | Out-Null
        Test-That ($LASTEXITCODE -eq 0) '[10] fake key helper built'
        $fakeKeyDir = Join-Path $repo 'tests/AIchatREVIT.FakeSetupKey/bin/Release/net48'
        $contactFile = Join-Path $work 'key-contact.iss'
        & (Join-Path $repo 'installer/read-contact.ps1') -Source (Join-Path $repo 'src/AIchatREVIT.Chat.Core/AddinInfo.cs') -OutFile $contactFile
        $keyOut = Join-Path $work 'setup-key'
        $isccOutput = & $isccPath '/Qp' "/DAppVersion=$appVersion" '/DBuildDate=01/12/2026' "/DOutRoot=$PackageRoot" "/O$keyOut" '/DNeedKey=1' "/DKeyHelperDir=$fakeKeyDir" "/DKeyContactFile=$contactFile" (Join-Path $repo 'installer/AIchatREVIT.iss') 2>&1
        $isccCode = $LASTEXITCODE
        Test-That ($isccCode -eq 0) "[10] installer with the key step compiled (ISCC exit code $isccCode)"
        if ($isccCode -ne 0) { $isccOutput | Select-Object -Last 20 | ForEach-Object { Write-Log "     $_" } }
        $keySetup = Join-Path $keyOut "AIchatREVIT-Setup-$appVersion.exe"
        if (Test-Path -LiteralPath $keySetup) {
            $helperLog = Join-Path $work 'key-helper.log'
            $env:AICHAT_FAKE_SETUPKEY_LOG = $helperLog
            $plainSetup = $setupPath
            $setupPath = $keySetup
            try {
                function Get-HelperActions { if (Test-Path -LiteralPath $helperLog) { @(Get-Content -LiteralPath $helperLog | ForEach-Object { ($_ -split ' ')[0] }) -join ',' } else { '' } }

                Test-SilentFirstInstallWithoutKey '[10a]'
                Test-That ((Get-HelperActions) -eq 'local') "[10a] helper asked only the local question, nothing sent (calls: $(Get-HelperActions))"

                Remove-Item -LiteralPath $helperLog -Force -ErrorAction SilentlyContinue
                $code = Invoke-Setup @('/REVIT=2024', '/KEYCAI=CD-EEEE-FFFF-GGGG-HHHH') '[10b]'
                Test-That ($code -eq 7) '[10b] wrong key: exit code 7'
                Test-NothingWritten '[10b]'
                Test-That ((Get-HelperActions) -eq 'local,key') "[10b] helper calls: $(Get-HelperActions)"

                Remove-Item -LiteralPath $helperLog -Force -ErrorAction SilentlyContinue
                $code = Invoke-Setup @('/REVIT=2024', '/KEYCAI=CD-AAAA-BBBB-CCCC-DDDD') '[10c]'
                Test-That ($code -eq 0) '[10c] right key: exit code 0'
                Test-Installed $me '2024' '[10c]'

                Remove-Item -LiteralPath $helperLog -Force -ErrorAction SilentlyContinue
                $code = Invoke-Setup @('/REVIT=2024') '[10d]'
                Test-That ($code -eq 0) '[10d] install over it without a key: exit code 0'
                Test-That ((Get-HelperActions) -eq '') "[10d] install over it does not run the helper (calls: $(Get-HelperActions))"
                Invoke-Uninstall $me '[10]'
                Test-NotInstalled $me '2024' '[10]'
            }
            finally {
                $setupPath = $plainSetup
                Remove-Item Env:AICHAT_FAKE_SETUPKEY_LOG -ErrorAction SilentlyContinue
            }
        }

        Write-Log '== 11. The real key helper starts and answers its local question (no network call)'
        if ($OfficialBuild) {
            # The folder build.ps1 packed (KeyHelperDir): its device DLL carries the server settings, the one next to the
            # helper in bin/ does not. NEED_KEY proves the packed helper is connected.
            $realHelper = Join-Path $PackageRoot 'setup-key/AIchatREVIT.SetupKey.exe'
            $expectedAnswer = 'NEED_KEY'
        }
        else {
            $realHelper = Join-Path $repo 'src/AIchatREVIT.SetupKey/bin/Release/net48/AIchatREVIT.SetupKey.exe'
            $expectedAnswer = 'NOT_CONNECTED'
        }
        Test-That (Test-Path -LiteralPath $realHelper) "[11] real helper built by build.ps1 ($realHelper)"
        if (Test-Path -LiteralPath $realHelper) {
            $answer = Join-Path $work 'key-result.txt'
            $process = Start-Process -FilePath $realHelper -ArgumentList @('local', "`"$answer`"", $appVersion, '2024') -Wait -PassThru
            Test-That ($process.ExitCode -eq 0) "[11] exit code 0 (got $($process.ExitCode))"
            Test-That ((Test-Path -LiteralPath $answer) -and ((Get-Content -LiteralPath $answer -TotalCount 1) -eq $expectedAnswer)) "[11] answers $expectedAnswer"
        }
    }
}
finally {
    if ($null -ne $fakeProcess) { Stop-Process -Id $fakeProcess.Id -Force -ErrorAction SilentlyContinue }
    foreach ($file in $createdClaudeFiles) { Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue }
    if ($xuatRoot -and -not $xuatExisted) { Remove-Item -LiteralPath $xuatRoot -Recurse -Force -ErrorAction SilentlyContinue }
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
    # 'cri <a with circumflex and grave><6 hex>': 11 chars, random, so never an existing account. The space and the
    # Vietnamese letter (written as a code point: this file stays ASCII) put both into the profile path, as for many
    # customers whose Windows account is their own name.
    $user = 'cri ' + [string][char]0x1EA7 + $suffix.Substring(0, 6)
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
        Test-That ([bool]$profilePath) "[8] profile of the temporary user found"
        if ($profilePath) {
            Write-Log "   profile path has a space: $($profilePath.Contains(' ')); has a non-ASCII letter: $($profilePath -match '[^\x00-\x7F]')"
            # The groups of the user's own token (SIDs are ASCII, so the console code page does not matter): no
            # Administrators group at all, medium integrity level. This is what Setup runs with.
            $groupsFile = Join-Path $shared 'groups.csv'
            $null = Start-AsUser $cmd @('/c', "whoami /groups /fo csv > `"$groupsFile`"") $credential $shared $userTemp $profilePath
            $groups = if (Test-Path -LiteralPath $groupsFile) { Get-Content -Raw -LiteralPath $groupsFile } else { '' }
            Test-That ($groups.Contains('S-1-5-32-545')) '[8] token read (has the Users group S-1-5-32-545)'
            Test-That (-not $groups.Contains('S-1-5-32-544')) '[8] token has no Administrators group (S-1-5-32-544): a standard user'
            Test-That ($groups.Contains('S-1-16-8192')) '[8] token integrity level is medium (S-1-16-8192), not high'
            $process = Start-AsUser (Join-Path $shared 'setup.exe') @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/REVIT=2025', "/LOG=`"$log`"") $credential $shared $userTemp $profilePath
            Write-Log "   setup as $user exit code $($process.ExitCode)"
            Test-That ($process.ExitCode -eq 0) '[8] setup as a standard user exit code 0 (no elevation asked)'
            if ($process.ExitCode -ne 0) { Show-LogTail $log }
            Test-LogNotAdmin $log '[8]'

            $areas = Get-Areas (Join-Path $profilePath 'AppData\Roaming') (Join-Path $profilePath 'AppData\Local')
            Test-Installed $areas '2025' '[8]'
            Test-SampleSkills $areas '2025' '[8]'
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
                Test-NoLeftovers $areas @() '[8]'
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

}
finally {
    $hostsText = [System.IO.File]::ReadAllText($hostsPath, $latin1)
    if ($hostsText.Contains($hostsBlock)) {
        [System.IO.File]::WriteAllText($hostsPath, $hostsText.Replace($hostsBlock, ''), $latin1)
        & ipconfig /flushdns | Out-Null
    }
}

Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
if ($failures.Count -gt 0) {
    Write-Log "RESULT: $($failures.Count) check(s) failed."
    exit 1
}
Write-Log 'RESULT: all checks passed.'
exit 0
