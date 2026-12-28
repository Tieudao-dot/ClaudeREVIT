<#
.SYNOPSIS
  Checks, on an add-in that is already built, what the management-server settings inside it are.

.DESCRIPTION
  Reads AIchatREVIT.Device.DeviceServerConfig.Default of the DLL in -AddinDirectory (the same code the add-in runs) and fails
  unless it is connected: a valid web app link and public key, not the test key. With -ExpectedFile (the temporary file
  build.ps1 embedded: link on line 1, public key on line 2) the DLL must also carry exactly these two values.
  Prints only the fingerprint of the public key. Never prints the link or the key, also not in error messages.
  Run it in a process of its own (build.ps1 does): loading the DLL locks the file until the process ends.

.EXAMPLE
  pwsh -NoProfile -File build/check-server-config.ps1 -AddinDirectory out/Revit2024/AIchatREVIT
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$AddinDirectory,
    [string]$ExpectedFile = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$folder = (Resolve-Path -LiteralPath $AddinDirectory).ProviderPath
[void][System.Reflection.Assembly]::LoadFrom((Join-Path $folder 'AIchatREVIT.Json.dll'))
$device = [System.Reflection.Assembly]::LoadFrom((Join-Path $folder 'AIchatREVIT.Device.dll'))
$type = $device.GetType('AIchatREVIT.Device.DeviceServerConfig', $true)
$config = $type.GetProperty('Default').GetValue($null)

if (-not $config.IsConnected) {
    # Problem is one of the names of DeviceConfigProblem (Empty, BadWebAppUrl, BadPublicKey, TestKey): no value in it.
    throw "Official build: the server settings are not usable ($($config.Problem)). Check the secrets AICHAT_WEBAPP_URL and AICHAT_PUBLIC_KEY (huong-dan-chu-du-an.md muc 8)."
}

if ($ExpectedFile) {
    $lines = @([System.IO.File]::ReadAllLines($ExpectedFile, [System.Text.Encoding]::UTF8))
    if ($lines.Count -ne 2) { throw 'Official build: the expected settings file must have two lines.' }
    $key = $null
    $parsed = $device.GetType('AIchatREVIT.Device.DevicePublicKey', $true).GetMethod('TryParse')
    $arguments = [object[]]@($lines[1], $null)
    if ($parsed.Invoke($null, $arguments)) { $key = $arguments[1] }
    if ($null -eq $key -or $config.WebApp.OriginalString -cne $lines[0] -or $config.PublicKey.Fingerprint -cne $key.Fingerprint) {
        throw 'Official build: the built add-in does not carry the values of this build (stale build output?).'
    }
}

Write-Host "   Server settings in $(Split-Path -Leaf (Split-Path -Parent $folder)): connected, public key fingerprint $($config.PublicKey.Fingerprint)"
exit 0
