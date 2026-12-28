<#
.SYNOPSIS
  Sign AIchatREVIT files with Authenticode (optional step, only when the owner has a code signing certificate).

.DESCRIPTION
  Used in two places, never on its own by a customer:
    - build.ps1 calls it for the add-in DLLs (out/Revit<version>/AIchatREVIT/AIchatREVIT*.dll) before packing;
    - Inno Setup (ISCC) calls it for the installer and the uninstaller, through the sign tool that build.ps1 passes
      with /S (installer/AIchatREVIT.iss, SignTool only when build.ps1 defines SignToolName).
  The certificate comes only from environment variables (never from parameters, so it is never on a command line that
  build.ps1 or ISCC could print):
    AICHAT_SIGN_PFX            path of a .pfx file (CI writes it from a repo secret to a temporary folder, then deletes it)
    AICHAT_SIGN_PFX_PASSWORD   its password (may be empty)
    AICHAT_SIGN_CERT_SHA1      or: thumbprint of a certificate in the Windows store of the current user
                               (USB token or cloud signing client that puts the certificate there)
    AICHAT_SIGN_TIMESTAMP_URL  optional RFC 3161 timestamp server; default below; 'none' = no timestamp (tests only)
    AICHAT_SIGNTOOL            optional full path of signtool.exe (default: newest Windows SDK, then PATH)
  Set exactly one of AICHAT_SIGN_PFX and AICHAT_SIGN_CERT_SHA1. With none of them this script refuses to run: callers
  check Test-SigningConfigured first and print "NOT SIGNED" instead.
  The password is passed to signtool.exe only; it is never written to the console, a file or a log. Messages are ASCII
  so Windows PowerShell 5.1 reads this file correctly without a BOM. Guide for the owner: docs/nang-cap/ky-so.md.

.EXAMPLE
  ./installer/sign.ps1 out/Revit2025/AIchatREVIT/AIchatREVIT.Addin.dll
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0, ValueFromRemainingArguments = $true)]
    [string[]]$Files
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Timestamp server used when AICHAT_SIGN_TIMESTAMP_URL is empty: the free RFC 3161 server of DigiCert, given in the
# signtool documentation of Microsoft. The timestamp keeps the signature valid after the certificate expires. The CA the
# owner buys from usually gives its own URL: put it in AICHAT_SIGN_TIMESTAMP_URL (docs/nang-cap/ky-so.md).
$DefaultTimestampUrl = 'http://timestamp.digicert.com'

function Find-SignTool {
    if ($env:AICHAT_SIGNTOOL) {
        if (-not (Test-Path -LiteralPath $env:AICHAT_SIGNTOOL -PathType Leaf)) { throw "AICHAT_SIGNTOOL does not point to a file: $($env:AICHAT_SIGNTOOL)" }
        return $env:AICHAT_SIGNTOOL
    }
    $kits = if (${env:ProgramFiles(x86)}) { Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin' } else { $null }
    if ($kits -and (Test-Path -LiteralPath $kits)) {
        $found = @(Get-ChildItem -LiteralPath $kits -Directory -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match '^\d+(\.\d+){3}$' } |
            Sort-Object { [version]$_.Name } -Descending |
            ForEach-Object { Join-Path $_.FullName 'x64\signtool.exe' } |
            Where-Object { Test-Path -LiteralPath $_ -PathType Leaf })
        if ($found.Count -gt 0) { return $found[0] }
        $plain = Join-Path $kits 'x64\signtool.exe'
        if (Test-Path -LiteralPath $plain -PathType Leaf) { return $plain }
    }
    $command = Get-Command 'signtool.exe' -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    throw 'signtool.exe not found. Install the Windows SDK (Signing Tools for Desktop Apps) or set AICHAT_SIGNTOOL.'
}

# Same reading as Test-SigningConfigured in build.ps1: a value of only spaces counts as empty (otherwise build.ps1 and this
# script would disagree on which certificate is set). The password is read here once and used in three places only: the
# argument for signtool.exe, the check below for old PowerShell, and hiding it in what signtool.exe prints.
$pfx = "$env:AICHAT_SIGN_PFX".Trim()
$sha1 = "$env:AICHAT_SIGN_CERT_SHA1".Trim()
$password = "$env:AICHAT_SIGN_PFX_PASSWORD"
if (-not $pfx -and -not $sha1) {
    throw 'No certificate: set AICHAT_SIGN_PFX (and AICHAT_SIGN_PFX_PASSWORD) or AICHAT_SIGN_CERT_SHA1. Without them build.ps1 does not call this script.'
}
if ($pfx -and $sha1) {
    throw 'Set only one of AICHAT_SIGN_PFX and AICHAT_SIGN_CERT_SHA1.'
}

# Every input is checked before anything else (also on a PC without Windows), so a wrong value gets a clear message.
$arguments = New-Object System.Collections.Generic.List[string]
$arguments.Add('sign')
$arguments.Add('/fd'); $arguments.Add('SHA256')
$arguments.Add('/d'); $arguments.Add('AIchatREVIT')
$described = New-Object System.Collections.Generic.List[string]
if ($pfx) {
    if (-not (Test-Path -LiteralPath $pfx -PathType Leaf)) { throw 'AICHAT_SIGN_PFX does not point to a file.' }
    $arguments.Add('/f'); $arguments.Add($pfx)
    if ($password) {
        # Windows PowerShell 5.1 (and PowerShell 7 before 7.3, or with $PSNativeCommandArgumentPassing = 'Legacy') does not
        # escape a double quote inside an argument of an .exe: signtool.exe would get a broken password, or a password cut
        # into several arguments. Refuse with a clear message instead of a confusing signtool error.
        $legacyPassing = ($PSVersionTable.PSVersion.Major -lt 7) -or ($PSVersionTable.PSVersion.Major -eq 7 -and $PSVersionTable.PSVersion.Minor -lt 3) -or
            ("$(Get-Variable -Name PSNativeCommandArgumentPassing -ValueOnly -ErrorAction SilentlyContinue)" -eq 'Legacy')
        if ($legacyPassing -and ($password.Contains('"') -or ($password -match '\s' -and $password.EndsWith('\')))) {
            throw 'This PowerShell cannot pass a .pfx password that has a double quote (or a space and a final backslash) to signtool.exe. Use PowerShell 7.3 or newer (pwsh), or export the .pfx again with another password.'
        }
        $arguments.Add('/p'); $arguments.Add($password)
    }
    $described.Add('certificate: .pfx file from AICHAT_SIGN_PFX')
}
else {
    if ($sha1 -notmatch '^[0-9A-Fa-f]{40}$') { throw 'AICHAT_SIGN_CERT_SHA1 must be 40 hexadecimal characters (the certificate thumbprint, without spaces).' }
    $arguments.Add('/sha1'); $arguments.Add($sha1)
    $described.Add("certificate: Windows store, thumbprint $sha1")
}

$timestamp = if ("$env:AICHAT_SIGN_TIMESTAMP_URL".Trim()) { "$env:AICHAT_SIGN_TIMESTAMP_URL".Trim() } else { $DefaultTimestampUrl }
if ($timestamp -eq 'none') {
    $described.Add('timestamp: NONE (test only; the signature stops being valid when the certificate expires)')
}
else {
    if ($timestamp -notmatch '^https?://[^\s"]+$') { throw 'AICHAT_SIGN_TIMESTAMP_URL must be an http(s) URL or none.' }
    $arguments.Add('/tr'); $arguments.Add($timestamp)
    $arguments.Add('/td'); $arguments.Add('SHA256')
    $described.Add("timestamp: $timestamp")
}

# Only files of this project are signed: never a file of Autodesk (Revit API) or of Claude Code, even if a caller passes
# one by mistake (build.ps1 passes AIchatREVIT*.dll, Inno Setup passes the installer and the uninstaller).
$otherVendor = '(?i)^(RevitAPI|RevitAddInUtility|AdWindows|UIFramework|Autodesk|claude)'
$targets = New-Object System.Collections.Generic.List[string]
foreach ($file in $Files) {
    if (-not $file) { continue }
    $full = (Resolve-Path -LiteralPath $file).ProviderPath
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { throw "Not a file: $file" }
    if ((Split-Path -Leaf $full) -match $otherVendor) { throw "Refusing to sign a file of another vendor: $(Split-Path -Leaf $full)" }
    $targets.Add($full)
    $arguments.Add($full)
}
if ($targets.Count -eq 0) { throw 'No file to sign.' }

if ($PSVersionTable.PSVersion.Major -ge 6 -and -not $IsWindows) {
    throw 'Signing needs Windows (signtool.exe).'
}

$signtool = Find-SignTool
# Only what is safe to show: never the argument list itself (it holds the password).
Write-Host "   signing $($targets.Count) file(s) with $signtool ($($described -join '; '))"
# 'Continue' while signtool.exe runs: with 'Stop', Windows PowerShell 5.1 ends this script at the first line signtool.exe
# writes to stderr (any warning or error), before the exit code is read and before the password is hidden in the text.
$ErrorActionPreference = 'Continue'
$output = & $signtool @arguments 2>&1
$code = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
foreach ($line in @($output)) {
    $text = "$line"
    if ($text.Trim().Length -eq 0) { continue }
    if ($password) { $text = $text.Replace($password, '***') }
    Write-Host "   $text"
}
if ($code -ne 0) { throw "signtool.exe failed with exit code $code" }

foreach ($target in $targets) {
    $signature = Get-AuthenticodeSignature -LiteralPath $target
    if ($null -eq $signature.SignerCertificate) { throw "No signature on $target after signtool.exe" }
    Write-Host "   signed: $(Split-Path -Leaf $target) (status $($signature.Status))"
}

exit 0
