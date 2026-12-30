<#
.SYNOPSIS
  Build AIchatREVIT for every supported Revit version, run the tests and lay out the add-in in out/.

.DESCRIPTION
  1. Check that no Autodesk file, certificate, key or Revit model is tracked by git.
  2. Build src/AIchatREVIT.Addin once per Revit version (2024 net48, 2025/2026 net8.0-windows, 2027 net10.0-windows).
     The project itself copies each build to out/Revit<version>/ (AIchatREVIT.addin + AIchatREVIT/*.dll).
  3. Run tests/AIchatREVIT.Tests (net48, net8.0, net10.0 on Windows, or only -TestFrameworks), one framework after
     another (never at the same time), in two passes and save .trx files to out/_kiem-tra/test/<pass>: first everything
     except Category=Flaky (and, with -ExcludeSlowTests, except
     HistoryRandomTests), then Category=Flaky, which also runs when the first pass failed. A red test of either pass fails
     the script, and so does a pass that ran no test (build/check-test-results.ps1).
     Hang detector: when no test starts or ends for 5 minutes, the test run is stopped and the unfinished test is named
     in the console (no memory dump).
  With -TestOnly only steps 1 and 3 run, on the one framework named by -TestFrameworks: the three test jobs of the full CI
  run use it, one framework per machine. Nothing is built into out/ and nothing is packed.
  4. Check out/ again for Autodesk files; check that the sample drawing skills (phase 5) are next to each add-in; copy the
     manual test lists (HUONG-DAN-THU*.md) and the skill-writing guide to the top of out/.
  4b. Code signing (optional, upgrade N9): only when the owner has a certificate, given by environment variables
     (AICHAT_SIGN_PFX + AICHAT_SIGN_PFX_PASSWORD, or AICHAT_SIGN_CERT_SHA1; see installer/sign.ps1 and
     docs/nang-cap/ky-so.md). Then the add-in DLLs (out/Revit<version>/AIchatREVIT/AIchatREVIT*.dll) are signed here, and
     ISCC signs the installer and the uninstaller through installer/sign.ps1 (step 5). Without a certificate the step
     prints "NOT SIGNED" and everything else runs as before. The password is never printed.
  5. Installer (phase 6): check what will be packed (installer/check-package.ps1), then, if Inno Setup 6 (ISCC.exe)
     is found, compile installer/AIchatREVIT.iss into out/installer/AIchatREVIT-Setup-<version>.exe. The version comes
     from <Version> in Directory.Build.props (the only place it is written). Without ISCC (Linux, Mac, a PC without
     Inno Setup) the step says so and is skipped, unless -RequireInstaller is given (CI).
     Next to the installer it writes out/installer/latest.json ({"v":1,"phienBan":...,"ngayPhatHanh":...,"tenFile":...}),
     the file a public release repo would carry for the device management server (nothing is published by this script).
  -Official (the official build, only on CI for refs/heads/main): the web app link and the public key of the owner's
     management server come from the environment variables AICHAT_WEBAPP_URL and AICHAT_PUBLIC_KEY (GitHub Actions
     Secrets). This script removes them from its environment at once, hands them to the build in a temporary file that
     is embedded into AIchatREVIT.Device.dll, deletes the file, and checks every built add-in
     (build/check-server-config.ps1). It prints only the fingerprint of the public key. Missing, malformed or test values
     stop the build. Without -Official the build stops when one of these variables is set, and when a built DLL carries
     embedded settings: every other build is "not connected". With -Official -PackageOnly no value is needed; the add-in
     already in out/ is checked.
  Messages are ASCII on purpose so Windows PowerShell 5.1 reads this file correctly without a BOM.

.EXAMPLE
  ./build.ps1
  ./build.ps1 -RevitVersions 2025 -SkipTests
  ./build.ps1 -RevitVersions 2024 -TestFrameworks net48 -ExcludeSlowTests -SkipInstaller   (normal CI run)
  ./build.ps1 -RequireInstaller
  ./build.ps1 -TestOnly -TestFrameworks net8.0   (one test job of the full CI run)
  ./build.ps1 -RequireInstaller -TrialInstaller   (also builds the trial installer WITHOUT device management, see below)
  ./build.ps1 -Iscc 'D:\Tools\Inno Setup 6\ISCC.exe'
  ./build.ps1 -Official -RequireInstaller -SkipTests   (official build, CI on main only)
  ./build.ps1 -PackageOnly    (out/Revit<version>/ already built: only sign, if configured, and pack the installer again)
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string[]]$RevitVersions = @('2024', '2025', '2026', '2027'),
    [switch]$SkipTests,
    [string[]]$TestFrameworks = @(),
    [switch]$ExcludeSlowTests,
    [switch]$SkipInstaller,
    [switch]$RequireInstaller,
    [switch]$TrialInstaller,
    [switch]$PackageOnly,
    [switch]$TestOnly,
    [switch]$Official,
    [string]$Iscc = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = $PSScriptRoot
$out = Join-Path $root 'out'
$forbiddenPattern = '(?i)(^|[\\/])(RevitAPI[^\\/]*\.dll|RevitAPIUI[^\\/]*\.dll|AdWindows\.dll|UIFramework[^\\/]*\.dll|[^\\/]*\.(pfx|p12|pem|snk|key|rvt|rfa|rte|rft))$'

$allRevitVersions = @('2024', '2025', '2026', '2027')

# Path of ISCC.exe (Inno Setup 6 compiler), or $null. Order: -Iscc, env ISCC, usual install folders, PATH.
# The install folders come before PATH: on PATH there may be only a Chocolatey shim (C:\ProgramData\chocolatey\bin\ISCC.exe,
# as on the GitHub Windows image), which has no Default.isl next to it, so the Vietnamese messages could not be compared.
function Find-Iscc {
    $candidates = New-Object System.Collections.Generic.List[string]
    if ($Iscc) { $candidates.Add($Iscc) }
    if ($env:ISCC) { $candidates.Add($env:ISCC) }
    $localPrograms = if ($env:LOCALAPPDATA) { Join-Path $env:LOCALAPPDATA 'Programs' } else { $null }
    foreach ($base in @(${env:ProgramFiles(x86)}, $env:ProgramFiles, $localPrograms)) {
        if ($base) { $candidates.Add((Join-Path (Join-Path $base 'Inno Setup 6') 'ISCC.exe')) }
    }
    $command = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    if ($command) { $candidates.Add($command.Source) }
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate -PathType Leaf)) { return $candidate }
    }
    return $null
}

# Keys of an .isl file, as "Section/Key" (comments and blank lines skipped).
function Get-IslKeys([string]$path) {
    $section = ''
    $keys = New-Object System.Collections.Generic.List[string]
    foreach ($line in [System.IO.File]::ReadAllLines($path, [System.Text.Encoding]::UTF8)) {
        $text = $line.Trim()
        if ($text.Length -eq 0 -or $text.StartsWith(';')) { continue }
        if ($text -match '^\[(.+)\]$') { $section = $Matches[1]; continue }
        $equals = $text.IndexOf('=')
        if ($equals -gt 0) { $keys.Add($section + '/' + $text.Substring(0, $equals).Trim()) }
    }
    return $keys
}

function Skip-Installer([string]$reason) {
    if ($RequireInstaller) { throw "Installer required but not built: $reason" }
    Write-Host "   SKIPPED: $reason"
}

# Code signing is on only when one of these environment variables has a value (installer/sign.ps1 reads them itself;
# nothing about the certificate goes through parameters or command lines that could be printed).
function Test-SigningConfigured {
    return [bool](("$env:AICHAT_SIGN_PFX").Trim() -or ("$env:AICHAT_SIGN_CERT_SHA1").Trim())
}

function Invoke-Dotnet {
    param([Parameter(Mandatory = $true)][string[]]$Arguments)
    Write-Host ">> dotnet $($Arguments -join ' ')"
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE"
    }
}

# True when the built DLL carries embedded management-server settings (only the official build may). The resource name is
# stored as UTF-8 in the metadata of the assembly; the same text as a constant in the code is UTF-16 and does not match.
function Test-HasServerConfig([string]$dll) {
    $content = [System.Text.Encoding]::GetEncoding(28591).GetString([System.IO.File]::ReadAllBytes($dll))
    return $content.Contains('AIchatREVIT.Device.server-config')
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

# Management-server settings (huong-dan-chu-du-an.md section 8). Read them and take them out of the environment before any
# program is started (git, dotnet, the tests, ISCC): none of them may see or log the values.
$webAppUrl = "$env:AICHAT_WEBAPP_URL".Trim()
$publicKey = "$env:AICHAT_PUBLIC_KEY".Trim()
$givenConfigFile = "$env:AICHAT_SERVER_CONFIG_FILE".Trim()
foreach ($name in @('AICHAT_WEBAPP_URL', 'AICHAT_PUBLIC_KEY', 'AICHAT_SERVER_CONFIG_FILE')) {
    Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue
}
if ($givenConfigFile) { throw 'AICHAT_SERVER_CONFIG_FILE is set. Only build.ps1 itself sets it, during an -Official build; clear it.' }
$onMain = ($env:GITHUB_ACTIONS -eq 'true' -and $env:GITHUB_REF -ceq 'refs/heads/main')
if ($Official) {
    if ($TrialInstaller -or $TestOnly) { throw '-Official cannot be combined with -TrialInstaller or -TestOnly.' }
    if (-not $onMain) { throw '-Official is only for CI on the main branch (GITHUB_ACTIONS=true and GITHUB_REF=refs/heads/main).' }
    if ($PackageOnly) {
        if ($webAppUrl -or $publicKey) { throw '-Official -PackageOnly builds nothing: AICHAT_WEBAPP_URL and AICHAT_PUBLIC_KEY must not be set.' }
    }
    else {
        $missing = @()
        if (-not $webAppUrl) { $missing += 'AICHAT_WEBAPP_URL' }
        if (-not $publicKey) { $missing += 'AICHAT_PUBLIC_KEY' }
        if ($missing.Count -gt 0) { throw "Official build: missing $($missing -join ' and '). Add the GitHub Actions secrets (huong-dan-chu-du-an.md muc 8)." }
        if ($webAppUrl -match '[\r\n]' -or $publicKey -match '[\r\n]') { throw 'Official build: AICHAT_WEBAPP_URL and AICHAT_PUBLIC_KEY must each be a single line.' }
    }
}
else {
    if ($webAppUrl -or $publicKey) {
        throw 'AICHAT_WEBAPP_URL / AICHAT_PUBLIC_KEY are set, but this is not the official build (-Official, only on main). A trial or ordinary build must never be connected to the management server: clear them.'
    }
    if ($TrialInstaller -and $onMain) { throw 'The main branch only produces the official installer: drop -TrialInstaller.' }
}

Write-Host '== 1. Check tracked files'
$tracked = @(& git -C $root ls-files)
if ($LASTEXITCODE -ne 0) { throw 'git ls-files failed' }
$bad = @($tracked | Where-Object { $_ -match $forbiddenPattern })
if ($bad.Count -gt 0) {
    throw "Forbidden files are tracked by git: $($bad -join ', ')"
}
Write-Host "   OK: $($tracked.Count) tracked files, none forbidden."

if ($TestOnly) {
    if ($SkipTests -or $PackageOnly) { throw '-TestOnly cannot be combined with -SkipTests or -PackageOnly' }
    # "pwsh -File build.ps1 -TestFrameworks net48,net8.0" arrives as ONE string, so the name is checked too.
    if ($TestFrameworks.Count -ne 1 -or @('net48', 'net8.0', 'net10.0') -notcontains $TestFrameworks[0]) {
        throw "-TestOnly needs exactly one -TestFrameworks value out of net48, net8.0, net10.0 (one framework per machine), got: $($TestFrameworks -join ' + ')"
    }
    Write-Host '== 2. Build of the add-in skipped (-TestOnly)'
    # Old results of this checkout must not count for this run (build/check-test-results.ps1 reads every .trx there).
    $oldResults = Join-Path $out '_kiem-tra/test'
    if (Test-Path -LiteralPath $oldResults) { Remove-Item -LiteralPath $oldResults -Recurse -Force }
}
elseif ($PackageOnly) {
    Write-Host '== 2. Build skipped (-PackageOnly): using the add-in already in out/'
}
elseif (Test-Path $out) {
    Remove-Item $out -Recurse -Force
}

if (-not $PackageOnly -and -not $TestOnly) { Write-Host '== 2. Build the add-in for each Revit version' }
$toBuild = if ($TestOnly) { @() } else { $RevitVersions }
$configFile = ''
$buildAccepted = $false
try {
    if ($Official -and -not $PackageOnly) {
        # Outside the repo and out/. Only its path goes to MSBuild (environment), never the values.
        $tempRoot = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { [System.IO.Path]::GetTempPath() }
        $configFile = Join-Path $tempRoot ('aichat-server-' + [guid]::NewGuid().ToString('N') + '.txt')
        [System.IO.File]::WriteAllLines($configFile, [string[]]@($webAppUrl, $publicKey), (New-Object System.Text.UTF8Encoding($false)))
        $env:AICHAT_SERVER_CONFIG_FILE = $configFile
    }
    foreach ($version in $toBuild) {
        if (-not $PackageOnly) {
            Invoke-Dotnet @('build', (Join-Path $root 'src/AIchatREVIT.Addin/AIchatREVIT.Addin.csproj'), '-c', $Configuration, "-p:RevitVersion=$version", '-nologo')
        }
        $manifest = Join-Path $out "Revit$version/AIchatREVIT.addin"
        $dll = Join-Path $out "Revit$version/AIchatREVIT/AIchatREVIT.Addin.dll"
        if (-not (Test-Path $manifest) -or -not (Test-Path $dll)) {
            throw "Add-in layout for Revit $version is missing in out/"
        }
        $addin = Join-Path $out "Revit$version/AIchatREVIT"
        $deviceDll = Join-Path $addin 'AIchatREVIT.Device.dll'
        if ($Official) {
            # A separate process: loading the DLL there does not lock it here (it is signed in step 4b).
            $checkShell = [System.Diagnostics.Process]::GetCurrentProcess().MainModule.FileName
            $checkArguments = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $root 'build/check-server-config.ps1'), '-AddinDirectory', $addin)
            if ($configFile) { $checkArguments += @('-ExpectedFile', $configFile) }
            & $checkShell @checkArguments
            if ($LASTEXITCODE -ne 0) { throw "Official build: the server settings of the Revit $version add-in did not pass the check (see above)." }
        }
        elseif ((Test-Path -LiteralPath $deviceDll) -and (Test-HasServerConfig $deviceDll)) {
            throw "Revit $version add-in carries embedded management-server settings, but this is not the official build. Delete bin/ and obj/ and build again."
        }
    }
    $buildAccepted = $true
}
finally {
    $env:AICHAT_SERVER_CONFIG_FILE = $null
    if ($configFile -and (Test-Path -LiteralPath $configFile)) { Remove-Item -LiteralPath $configFile -Force }
    # A rejected official build may carry a wrong secret (a Sheet link, a key pasted in the wrong box) inside its DLLs, and CI
    # uploads out/ even after a failure: delete everything that was built with those values.
    if ($Official -and -not $PackageOnly -and -not $buildAccepted) {
        foreach ($folder in @($out, (Join-Path $root 'src/AIchatREVIT.Device/obj'), (Join-Path $root 'src/AIchatREVIT.Device/bin'))) {
            if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
        }
    }
}

# The helper of the key step (src/AIchatREVIT.SetupKey). Built in every build so that it cannot break unnoticed; only the
# official build (-Official, step 5) packs it, together with the Revit 2024 device DLL that carries the server settings.
if (-not $PackageOnly -and -not $TestOnly) {
    Write-Host '== 2b. Build the install-key helper'
    Invoke-Dotnet @('build', (Join-Path $root 'src/AIchatREVIT.SetupKey/AIchatREVIT.SetupKey.csproj'), '-c', $Configuration, '-nologo')
}

if (-not $SkipTests -and -not $PackageOnly) {
    Write-Host '== 3. Run tests'
    $results = Join-Path $out '_kiem-tra/test'
    # Two passes with complementary filters. The slow exclusion (normal CI run) applies to the first pass only.
    $mainFilter = 'Category!=Flaky'
    if ($ExcludeSlowTests) { $mainFilter += '&FullyQualifiedName!~AIchatREVIT.Tests.Chat.History.HistoryRandomTests.' }
    $passes = @(
        @{ Name = 'main'; Filter = $mainFilter },
        @{ Name = 'flaky'; Filter = 'Category=Flaky' }
    )
    # Frameworks that must show up in the results of every pass (must match TargetFrameworks of the test project).
    if ($TestFrameworks.Count -gt 0) { $expected = $TestFrameworks }
    elseif ([System.IO.Path]::DirectorySeparatorChar -eq '\') { $expected = @('net48', 'net8.0', 'net10.0') }
    else { $expected = @('net10.0') }
    # One "dotnet test" per framework (-f takes one), one after another in the order of $expected (net48 first), also without
    # -TestFrameworks: a single call would run the frameworks at the same time and overload the CI machine
    # (docs/ban-giao/ci-rut-ngan.md). A red framework does not stop the ones after it.
    $runs = @($expected)

    $failed = New-Object System.Collections.Generic.List[string]
    foreach ($pass in $passes) {
        $passResults = Join-Path $results $pass.Name
        foreach ($framework in $runs) {
            Write-Host "   == Test pass '$($pass.Name)' $framework (filter $($pass.Filter))"
            # A hung test must not block the run until the CI job times out: after 5 minutes in which no test starts or ends,
            # vstest "blame" kills that test host and names the unfinished test. Dump type "none": no memory dump (a dump is
            # large, can hold environment data, and CI uploads out/).
            $testArguments = @('test', (Join-Path $root 'tests/AIchatREVIT.Tests/AIchatREVIT.Tests.csproj'), '-c', $Configuration, '-nologo', '--filter', $pass.Filter, '--logger', "trx;LogFilePrefix=AIchatREVIT.Tests.$($pass.Name)", '--logger', 'console;verbosity=detailed', '--blame-hang-timeout', '5m', '--blame-hang-dump-type', 'none', '--results-directory', $passResults)
            $testArguments += @('-f', $framework)
            try {
                Invoke-Dotnet $testArguments
            }
            catch {
                $failed.Add("$($pass.Name) $framework".Trim() + ": $($_.Exception.Message)")
            }
            finally {
                # Blame writes Sequence*.xml under the results folder when a test did not finish: print those tests, then
                # delete the files so that none of them goes into the uploaded out/. The same file is there twice (run folder
                # and .trx folder): each test is printed once. DisplayName carries the arguments of a theory case.
                $unfinished = @{}
                foreach ($file in @(Get-ChildItem -LiteralPath $passResults -Recurse -File -Filter 'Sequence*.xml' -ErrorAction SilentlyContinue)) {
                    try {
                        $sequence = [xml](Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8)
                        foreach ($test in $sequence.SelectNodes('//Test[@Completed="False"]')) {
                            $name = $test.GetAttribute('DisplayName')
                            if (-not $unfinished.ContainsKey($name)) {
                                $unfinished[$name] = $true
                                Write-Host "   UNFINISHED TEST: $name"
                            }
                        }
                    }
                    catch {
                        Write-Host "   WARNING: cannot read $($file.Name): $($_.Exception.Message)"
                    }
                    Remove-Item -LiteralPath $file.FullName -Force -ErrorAction SilentlyContinue
                }
            }
        }
        # A filter that matches nothing exits 0: a pass without a single executed test is a failure.
        try {
            & (Join-Path $root 'build/check-test-results.ps1') -ResultsDirectory $passResults -Framework $expected -Pass $pass.Name
        }
        catch {
            $failed.Add($_.Exception.Message)
        }
    }
    if ($failed.Count -gt 0) {
        throw "Tests failed: $($failed -join ' | ')"
    }
}

if ($TestOnly) {
    Write-Host '== Done. Tests only (-TestOnly).'
    return
}

Write-Host '== 4. Check out/ for Autodesk files'
$badOut = @(Get-ChildItem $out -Recurse -File | Where-Object { $_.FullName -match $forbiddenPattern })
if ($badOut.Count -gt 0) {
    throw "Forbidden files found in out/: $($badOut.FullName -join ', ')"
}

# Stage 5 (drawing skills): the sample skills (label Default) must sit next to the add-in DLL, so the installer packs them
# with the add-in of every Revit version (installer/check-package.ps1 checks this again before packing).
foreach ($version in $RevitVersions) {
    $skills = @(Get-ChildItem (Join-Path $out "Revit$version/AIchatREVIT/skills") -Recurse -File -Filter 'SKILL.md' -ErrorAction SilentlyContinue)
    if ($skills.Count -lt 1) {
        throw "Sample drawing skills are missing in out/Revit$version/AIchatREVIT/skills"
    }
}

# Manual test lists for the owner, at the top of out/ (never packed by the installer, which only takes out/Revit<version>/).
# HUONG-DAN-THU.md is the newest stage checklist (BuildLayoutTests checks it); the earlier checklists it points to
# (HUONG-DAN-THU-GD<n>.md, KiemLaiGd7Tests checks every one is copied), the upgrade checklists of both lanes
# (HUONG-DAN-THU-NC<n>.md, NC0-NC6 from the Revit-command lane, NC7-NC9 from the chat lane, NC10 from the merge step), the
# second upgrade round (HUONG-DAN-THU-M<k>.md, M0-M5), the
# device-management checklist (HUONG-DAN-THU-QLTB.md), the settings / login / greeting checklist (HUONG-DAN-THU-CAI-DAT.md) and the skill-writing guide sit next to it.
$readme = Join-Path $root 'docs/checklist-gd7.md'
if (Test-Path $readme) {
    Copy-Item $readme (Join-Path $out 'HUONG-DAN-THU.md')
}
foreach ($doc in @(@('docs/checklist-gd1.md', 'HUONG-DAN-THU-GD1.md'), @('docs/checklist-gd2.md', 'HUONG-DAN-THU-GD2.md'), @('docs/checklist-gd3.md', 'HUONG-DAN-THU-GD3.md'), @('docs/checklist-gd4.md', 'HUONG-DAN-THU-GD4.md'), @('docs/checklist-gd5.md', 'HUONG-DAN-THU-GD5.md'), @('docs/checklist-gd6.md', 'HUONG-DAN-THU-GD6.md'), @('docs/checklist-nc0.md', 'HUONG-DAN-THU-NC0.md'), @('docs/checklist-nc1.md', 'HUONG-DAN-THU-NC1.md'), @('docs/checklist-nc2.md', 'HUONG-DAN-THU-NC2.md'), @('docs/checklist-nc3.md', 'HUONG-DAN-THU-NC3.md'), @('docs/checklist-nc4.md', 'HUONG-DAN-THU-NC4.md'), @('docs/checklist-nc5.md', 'HUONG-DAN-THU-NC5.md'), @('docs/checklist-nc6.md', 'HUONG-DAN-THU-NC6.md'), @('docs/checklist-nc7.md', 'HUONG-DAN-THU-NC7.md'), @('docs/checklist-nc8.md', 'HUONG-DAN-THU-NC8.md'), @('docs/checklist-nc9.md', 'HUONG-DAN-THU-NC9.md'), @('docs/checklist-nc10.md', 'HUONG-DAN-THU-NC10.md'), @('docs/checklist-m0.md', 'HUONG-DAN-THU-M0.md'), @('docs/checklist-m1.md', 'HUONG-DAN-THU-M1.md'), @('docs/checklist-m2.md', 'HUONG-DAN-THU-M2.md'), @('docs/checklist-m3.md', 'HUONG-DAN-THU-M3.md'), @('docs/checklist-m4.md', 'HUONG-DAN-THU-M4.md'), @('docs/checklist-m5.md', 'HUONG-DAN-THU-M5.md'), @('docs/checklist-lv1.md', 'HUONG-DAN-THU-LV1.md'), @('docs/viet-skill-ve.md', 'VIET-SKILL-VE.md'), @('docs/checklist-qltb.md', 'HUONG-DAN-THU-QLTB.md'), @('docs/checklist-cai-dat.md', 'HUONG-DAN-THU-CAI-DAT.md'), @('docs/checklist-ux2.md', 'HUONG-DAN-THU-UX2.md'), @('docs/checklist-ux3.md', 'HUONG-DAN-THU-UX3.md'), @('docs/checklist-lich-su.md', 'HUONG-DAN-THU-LICH-SU.md'), @('docs/checklist-ten-tro-ly.md', 'HUONG-DAN-THU-TEN-TRO-LY.md'), @('docs/checklist-fb-cua-so.md', 'HUONG-DAN-THU-FB-CUA-SO.md'), @('docs/checklist-tmda-1.md', 'HUONG-DAN-THU-TMDA-1.md'), @('docs/checklist-tmda-2.md', 'HUONG-DAN-THU-TMDA-2.md'), @('docs/checklist-tmda-3.md', 'HUONG-DAN-THU-TMDA-3.md'), @('docs/checklist-tmda-4.md', 'HUONG-DAN-THU-TMDA-4.md'), @('docs/checklist-fb-chan-file-mention.md', 'HUONG-DAN-THU-CHAN-FILE.md'), @('docs/checklist-fb-bot-thong-bao.md', 'HUONG-DAN-THU-BOT-THONG-BAO.md'), @('docs/checklist-fb-dinh-kem.md', 'HUONG-DAN-THU-DINH-KEM.md'), @('docs/checklist-fb-tu-nen.md', 'HUONG-DAN-THU-TU-NEN.md'), @('docs/checklist-gop-23-12.md', 'HUONG-DAN-THU-GOP-23-12.md'), @('docs/checklist-fb-tu-nen-nac-1.md', 'HUONG-DAN-THU-DO-DO-DAI.md'), @('docs/checklist-gop-khe-trao.md', 'HUONG-DAN-THU-KHE-TRAO.md'), @('docs/checklist-cong-mcp.md', 'HUONG-DAN-THU-CONG.md'), @('docs/checklist-ve-shop-a2.md', 'HUONG-DAN-THU-VE-SHOP-A2.md'), @('docs/ve-shop/skill/ve-shop/SKILL.md', 'SKILL-VE-SHOP.md'), @('docs/checklist-ve-shop-a1.md', 'HUONG-DAN-THU-VE-SHOP-A1.md'), @('docs/checklist-ve-shop-b2.md', 'HUONG-DAN-THU-VE-SHOP-B2.md'), @('docs/checklist-ve-shop-a5.md', 'HUONG-DAN-THU-VE-SHOP-A5.md'), @('docs/checklist-ve-shop-a3.md', 'HUONG-DAN-THU-VE-SHOP-A3.md'), @('docs/checklist-ve-shop-a6.md', 'HUONG-DAN-THU-VE-SHOP-A6.md'), @('docs/checklist-ve-shop-a4.md', 'HUONG-DAN-THU-VE-SHOP-A4.md'), @('docs/checklist-ve-shop-doi-file.md', 'HUONG-DAN-THU-VE-SHOP-DOI-FILE.md'), @('docs/checklist-ve-shop-a7.md', 'HUONG-DAN-THU-VE-SHOP-A7.md'), @('docs/checklist-ve-shop-a8.md', 'HUONG-DAN-THU-VE-SHOP-A8.md'), @('docs/checklist-ve-shop-a9.md', 'HUONG-DAN-THU-VE-SHOP-A9.md'), @('docs/ve-shop/thu-tay.md', 'HUONG-DAN-THU-VE-SHOP-TONG.md'), @('docs/checklist-ve-shop-b1.md', 'HUONG-DAN-THU-VE-SHOP-B1.md'), @('docs/checklist-fb-dung-thu.md', 'HUONG-DAN-THU-FB-DUNG-THU.md'), @('docs/checklist-tu-dong.md', 'HUONG-DAN-THU-TU-DONG.md'), @('docs/checklist-quyen-tinh-nang.md', 'HUONG-DAN-THU-QUYEN-TINH-NANG.md'), @('docs/checklist-hai-nhanh.md', 'HUONG-DAN-THU-HAI-NHANH.md'), @('docs/checklist-key-cai-dat.md', 'HUONG-DAN-THU-KEY-CAI-DAT.md'))) {
    $source = Join-Path $root $doc[0]
    if (Test-Path $source) {
        Copy-Item $source (Join-Path $out $doc[1])
    }
}

Write-Host '== 4b. Code signing (optional)'
$signing = Test-SigningConfigured
if (-not $signing) {
    Write-Host '   NOT SIGNED (chua ky): no certificate configured (AICHAT_SIGN_PFX or AICHAT_SIGN_CERT_SHA1 is empty).'
    Write-Host '   The add-in and the installer work the same; Windows SmartScreen and Revit warn about an unknown publisher.'
}
else {
    $signScript = Join-Path $root 'installer/sign.ps1'
    foreach ($version in $RevitVersions) {
        $dlls = @(Get-ChildItem -LiteralPath (Join-Path $out "Revit$version/AIchatREVIT") -File -Filter 'AIchatREVIT*.dll' | ForEach-Object { $_.FullName })
        if ($dlls.Count -lt 1) { throw "No AIchatREVIT*.dll to sign in out/Revit$version/AIchatREVIT" }
        Write-Host "   Revit ${version}:"
        & $signScript @dlls
    }
}

Write-Host '== 5. Installer'
$missingVersions = @($allRevitVersions | Where-Object { $RevitVersions -notcontains $_ })
if ($SkipInstaller) {
    Skip-Installer 'switch -SkipInstaller was given.'
}
elseif ($missingVersions.Count -gt 0) {
    Skip-Installer "the installer needs all four Revit versions; not built: $($missingVersions -join ', ')."
}
else {
    & (Join-Path $root 'installer/check-package.ps1') -OutRoot $out -RevitVersions $allRevitVersions
    if ($LASTEXITCODE -ne 0) { throw 'installer/check-package.ps1 found files that must not be packed (see above).' }

    $isccPath = Find-Iscc
    if (-not $isccPath) {
        Skip-Installer 'ISCC.exe (Inno Setup 6) not found. Install Inno Setup 6, or pass -Iscc <path to ISCC.exe>.'
    }
    else {
        [xml]$props = Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw
        $versionNode = $props.SelectSingleNode('/Project/PropertyGroup/Version')
        $version = if ($versionNode) { $versionNode.InnerText.Trim() } else { '' }
        if (-not ($version -match '^\d{2}\.([1-9]|1[0-2])\.[1-9]\d*$')) { throw "Directory.Build.props: <Version> must look like YY.M.N (year, month, number of the build in the month; e.g. 27.1.2), found '$version'" }

        # Every message of Inno Setup's Default.isl must have a Vietnamese text, so no English is left on screen.
        $defaultIsl = Join-Path (Split-Path -Parent $isccPath) 'Default.isl'
        if (Test-Path -LiteralPath $defaultIsl) {
            $ours = Get-IslKeys (Join-Path $root 'installer/Vietnamese.isl')
            $missingKeys = @(Get-IslKeys $defaultIsl | Where-Object { $ours -notcontains $_ })
            if ($missingKeys.Count -gt 0) {
                throw "installer/Vietnamese.isl lacks these messages of $defaultIsl : $($missingKeys -join ', ')"
            }
            Write-Host "   OK: Vietnamese.isl covers every message of $defaultIsl"
        }
        elseif ($RequireInstaller) {
            throw "$defaultIsl not found, so installer/Vietnamese.isl cannot be compared with it. Pass -Iscc <ISCC.exe in the Inno Setup 6 folder>."
        }
        else {
            Write-Host "   WARNING: $defaultIsl not found; Vietnamese messages not compared."
        }

        $installerOut = Join-Path $out 'installer'
        # Packing date shown on the installer welcome page ("Phien ban YY.M.N, build ngay dd/MM/yyyy"): today, local time.
        $buildDate = (Get-Date).ToString('dd/MM/yyyy', [System.Globalization.CultureInfo]::InvariantCulture)
        $isccArguments = New-Object System.Collections.Generic.List[string]
        foreach ($argument in @('/Qp', "/DAppVersion=$version", "/DBuildDate=$buildDate", "/DOutRoot=$out", "/O$installerOut")) { $isccArguments.Add($argument) }
        if ($signing) {
            # Inno Setup signs Setup.exe and the uninstaller with this command; $q is a quote and $f the quoted file name
            # (Inno Setup SignTool syntax, single quotes so PowerShell leaves them alone). Only paths, never the password:
            # installer/sign.ps1 reads the certificate from the environment that ISCC inherits from this script.
            # A $ inside a path would start such a sequence: Inno Setup reads $$ as one $.
            $shell = [System.Diagnostics.Process]::GetCurrentProcess().MainModule.FileName.Replace('$', '$$')
            $signScriptPath = (Join-Path $root 'installer\sign.ps1').Replace('$', '$$')
            $signCommand = '$q' + $shell + '$q -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $q' + $signScriptPath + '$q $f'
            $isccArguments.Add('/DSignToolName=aichatrevit')
            $isccArguments.Add('/Saichatrevit=' + $signCommand)
        }
        # Key asked at install time: the official installer only. Every other installer (rvt/... builds, the trial) has no key
        # step and does not carry the helper. The link of the server never appears here: it is inside the device DLL.
        if ($Official) {
            $keyDir = Join-Path $out 'setup-key'
            if (Test-Path -LiteralPath $keyDir) { Remove-Item -LiteralPath $keyDir -Recurse -Force }
            New-Item -ItemType Directory -Path $keyDir | Out-Null
            $keyExe = Join-Path $keyDir 'AIchatREVIT.SetupKey.exe'
            Copy-Item -LiteralPath (Join-Path $root "src/AIchatREVIT.SetupKey/bin/$Configuration/net48/AIchatREVIT.SetupKey.exe") -Destination $keyExe
            foreach ($name in @('AIchatREVIT.Device.dll', 'AIchatREVIT.Json.dll')) {
                Copy-Item -LiteralPath (Join-Path $out "Revit2024/AIchatREVIT/$name") -Destination (Join-Path $keyDir $name)
            }
            if ($signing) { & (Join-Path $root 'installer/sign.ps1') $keyExe }
            $contactFile = Join-Path $out 'key-contact.iss'
            & (Join-Path $root 'installer/read-contact.ps1') -Source (Join-Path $root 'src/AIchatREVIT.Chat.Core/AddinInfo.cs') -OutFile $contactFile
            foreach ($argument in @('/DNeedKey=1', "/DKeyHelperDir=$keyDir", "/DKeyContactFile=$contactFile")) { $isccArguments.Add($argument) }
        }
        $isccArguments.Add((Join-Path $root 'installer/AIchatREVIT.iss'))
        Write-Host ">> $isccPath (version $version, signed: $signing)"
        & $isccPath @isccArguments
        if ($LASTEXITCODE -ne 0) { throw "ISCC failed with exit code $LASTEXITCODE" }
        $setup = Join-Path $installerOut "AIchatREVIT-Setup-$version.exe"
        if (-not (Test-Path -LiteralPath $setup)) { throw "Installer not found after ISCC: $setup" }
        Write-Host "   OK: $setup ($([math]::Round((Get-Item -LiteralPath $setup).Length / 1MB, 1)) MB)"
        if ($signing) {
            $signature = Get-AuthenticodeSignature -LiteralPath $setup
            if ($null -eq $signature.SignerCertificate) { throw "The installer is not signed although a certificate is configured: $setup" }
            Write-Host "   SIGNED: $setup (status $($signature.Status), signer $($signature.SignerCertificate.Subject))"
        }
        else {
            Write-Host '   NOT SIGNED (chua ky): the installer has no digital signature.'
        }

        # Device management (docs/quan-ly-thiet-bi/giao-thuc.md section 9): latest.json goes with each release on the public
        # release repo (when the owner creates it and agrees to publish; nothing is published from here). The owner's server
        # reads only "phienBan" from it.
        $latest = Join-Path $installerOut 'latest.json'
        $latestJson = '{"v":1,"phienBan":"' + $version + '","ngayPhatHanh":"' + (Get-Date).ToUniversalTime().ToString('yyyy-MM-dd') + '","tenFile":"AIchatREVIT-Setup-' + $version + '.exe"}'
        [System.IO.File]::WriteAllText($latest, $latestJson, (New-Object System.Text.UTF8Encoding($false)))
        Write-Host "   OK: $latest"

        # Trial installer WITHOUT device management (owner's request 10/12/2026; for trying only, never published). Off unless
        # -TrialInstaller is given, so the official installer above is unchanged. Same files, same signing; the .iss is compiled
        # again with /DNoDevice=1 (no data page / "Toi dong y" box, no uninstall report) into out/installer-thu/ (a separate folder,
        # so the steps that look for out/installer/AIchatREVIT-Setup-*.exe still find exactly the official one).
        if ($TrialInstaller) {
            # The add-in itself must be "not connected to the management server" (empty link and public key in
            # DeviceServerSettings.cs): then it asks the server nothing, locks nobody, and has no activation step.
            $settingsText = Get-Content -LiteralPath (Join-Path $root 'src/AIchatREVIT.Device/DeviceServerSettings.cs') -Raw
            if ($settingsText -notmatch 'WebAppUrl\s*=\s*"";' -or $settingsText -notmatch 'PublicKeyJson\s*=\s*\"\"\"\s*\"\"\";') {
                throw 'Trial installer: DeviceServerSettings.cs has a web app link or public key filled in, so the add-in would connect to the management server. Empty them or drop -TrialInstaller.'
            }
            $trialOut = Join-Path $out 'installer-thu'
            $trialArguments = New-Object System.Collections.Generic.List[string]
            foreach ($argument in $isccArguments) {
                if ($argument -like '/O*') { $trialArguments.Add("/O$trialOut") }
                elseif ($argument -like '*AIchatREVIT.iss') { $trialArguments.Add('/DNoDevice=1'); $trialArguments.Add($argument) }
                else { $trialArguments.Add($argument) }
            }
            Write-Host ">> $isccPath (TRIAL, no device management, version $version)"
            & $isccPath @trialArguments
            if ($LASTEXITCODE -ne 0) { throw "ISCC (trial installer) failed with exit code $LASTEXITCODE" }
            $trialSetup = Join-Path $trialOut "AIchatREVIT-Setup-$version-thu.exe"
            if (-not (Test-Path -LiteralPath $trialSetup)) { throw "Trial installer not found after ISCC: $trialSetup" }
            Write-Host "   OK: $trialSetup ($([math]::Round((Get-Item -LiteralPath $trialSetup).Length / 1MB, 1)) MB)"
        }
    }
}

Write-Host '== Done. Contents of out/:'
Get-ChildItem $out -Recurse -File | ForEach-Object { $_.FullName.Substring($out.Length + 1) } | Sort-Object | ForEach-Object { Write-Host "   $_" }
