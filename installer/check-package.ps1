<#
.SYNOPSIS
  Check what the AIchatREVIT installer will pack: every file under out/Revit<version>/ (recursively).

.DESCRIPTION
  The installer (installer/AIchatREVIT.iss) packs out/Revit<version>/* recursively, with no hard-coded file names.
  So before ISCC runs, this script makes sure nothing that must never ship is in those folders:
    - Autodesk files: RevitAPI*.dll, RevitAPIUI*.dll, AdWindows.dll, UIFramework*.dll, families, templates, models;
    - Claude Code: claude.exe / claude (any claude*.exe), the npm package folder @anthropic-ai, cli.js of that package;
    - certificates and keys: *.pfx, *.p12, *.pem, *.snk, *.key;
    - any executable or script (*.exe, *.msi, *.bat, *.cmd, *.ps1, *.vbs, *.js): the add-in is a set of DLLs, and
      drawing skills are plain text (CLAUDE.md: "Skill ve chi la chu").
  It also checks that each version folder has the layout Revit expects (AIchatREVIT.addin + AIchatREVIT/AIchatREVIT.Addin.dll).
  Folders other than out/Revit<version>/ (for example out/_kiem-tra) are not packed and not checked.
  Exit code 0 = OK, 1 = problem (the reason is printed). Messages are ASCII (Windows PowerShell 5.1 reads files without BOM as ANSI).

.EXAMPLE
  ./installer/check-package.ps1 -OutRoot out
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$OutRoot,
    [string[]]$RevitVersions = @('2024', '2025', '2026', '2027')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Matched against the path relative to out/Revit<version>/, with '/' as separator.
$forbiddenPatterns = @(
    @{ Pattern = '(^|/)RevitAPI[^/]*\.dll$'; Reason = 'Autodesk file' },
    @{ Pattern = '(^|/)RevitAPIUI[^/]*\.dll$'; Reason = 'Autodesk file' },
    @{ Pattern = '(^|/)AdWindows\.dll$'; Reason = 'Autodesk file' },
    @{ Pattern = '(^|/)UIFramework[^/]*\.dll$'; Reason = 'Autodesk file' },
    @{ Pattern = '\.(rvt|rfa|rte|rft)$'; Reason = 'Revit model, family or template' },
    @{ Pattern = '(^|/)claude(\.exe)?$'; Reason = 'Claude Code file' },
    @{ Pattern = '(^|/)claude[^/]*\.exe$'; Reason = 'Claude Code file' },
    @{ Pattern = '(^|/)@anthropic-ai(/|$)'; Reason = 'Claude Code package' },
    @{ Pattern = '(^|/)node_modules(/|$)'; Reason = 'npm package (Claude Code is never bundled)' },
    @{ Pattern = '\.(pfx|p12|pem|snk|key)$'; Reason = 'certificate or key' },
    @{ Pattern = '\.(exe|msi|bat|cmd|ps1|vbs|js)$'; Reason = 'executable or script' }
)

$problems = New-Object System.Collections.Generic.List[string]

if (-not (Test-Path -LiteralPath $OutRoot -PathType Container)) {
    Write-Host "check-package: folder not found: $OutRoot"
    exit 1
}
$root = (Resolve-Path -LiteralPath $OutRoot).Path

$total = 0
foreach ($version in $RevitVersions) {
    $dir = Join-Path $root "Revit$version"
    if (-not (Test-Path -LiteralPath $dir -PathType Container)) {
        $problems.Add("Revit${version}: folder missing ($dir)")
        continue
    }
    if (-not (Test-Path -LiteralPath (Join-Path $dir 'AIchatREVIT.addin') -PathType Leaf)) {
        $problems.Add("Revit${version}: AIchatREVIT.addin missing")
    }
    if (-not (Test-Path -LiteralPath (Join-Path (Join-Path $dir 'AIchatREVIT') 'AIchatREVIT.Addin.dll') -PathType Leaf)) {
        $problems.Add("Revit${version}: AIchatREVIT/AIchatREVIT.Addin.dll missing")
    }

    $base = (Resolve-Path -LiteralPath $dir).Path.TrimEnd('\', '/')
    foreach ($item in Get-ChildItem -LiteralPath $dir -Recurse -Force) {
        $relative = $item.FullName.Substring($base.Length + 1).Replace('\', '/')
        if (-not $item.PSIsContainer) { $total++ }
        foreach ($rule in $forbiddenPatterns) {
            if ($relative -match ('(?i)' + $rule.Pattern)) {
                $problems.Add("Revit${version}/${relative}: $($rule.Reason)")
                break
            }
        }
    }
}

if ($problems.Count -gt 0) {
    Write-Host 'check-package: the installer must not pack these:'
    $problems | ForEach-Object { Write-Host "   $_" }
    exit 1
}

Write-Host "check-package: OK, $total files in $($RevitVersions.Count) Revit version folders, none forbidden."
exit 0
