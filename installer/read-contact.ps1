<#
.SYNOPSIS
  Writes the contact of the plugin owner, taken from AddinInfo.cs, as an Inno Setup include file for the key step.

.DESCRIPTION
  src/AIchatREVIT.Chat.Core/AddinInfo.cs is the only place that holds the contact name and phone number. The installer with the
  key step (/DNeedKey) includes the file written here (/DKeyContactFile=...). A file, not /DContactPhone on the command line:
  a quoted #define keeps the leading zero of the number for certain. Stops with an error when a value cannot be read, when
  both are empty, or when a value has a character that would break the include or the Pascal string it ends up in.
  Messages are ASCII (Windows PowerShell 5.1 reads files without BOM as ANSI).

.EXAMPLE
  ./installer/read-contact.ps1 -Source src/AIchatREVIT.Chat.Core/AddinInfo.cs -OutFile out/key-contact.iss
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$OutFile
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$text = [System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $Source).ProviderPath, [System.Text.Encoding]::UTF8)

function Read-Constant([string]$name) {
    $found = [regex]::Matches($text, '(?m)^\s*public const string ' + $name + ' = "([^"\\\r\n]*)";')
    if ($found.Count -ne 1) { throw "read-contact: cannot read the constant $name from $Source" }
    $value = $found[0].Groups[1].Value.Trim()
    if ($value -match "['{}]|[\x00-\x1F]") { throw "read-contact: the constant $name has a character the installer cannot carry (' { } or a control character)" }
    return $value
}

$name = Read-Constant 'DefaultContactName'
$phone = Read-Constant 'DefaultContactPhone'
if (-not $name -and -not $phone) { throw "read-contact: both DefaultContactName and DefaultContactPhone are empty in $Source" }

$lines = @(('#define ContactName "' + $name + '"'), ('#define ContactPhone "' + $phone + '"'))
[System.IO.File]::WriteAllLines($OutFile, [string[]]$lines, (New-Object System.Text.UTF8Encoding($true)))
