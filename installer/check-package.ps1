<#
.SYNOPSIS
  Check what the AIchatREVIT installer will pack: every file under out/Revit<version>/ (recursively).

.DESCRIPTION
  The installer (installer/AIchatREVIT.iss) packs out/Revit<version>/* recursively, with no hard-coded file names.
  So before ISCC runs, this script makes sure nothing that must never ship is in those folders:
    - Autodesk files: Revit*.dll (RevitAPI, RevitAPIUI, RevitAddInUtility...), Autodesk*.dll, AdWindows.dll,
      UIFramework*.dll, families, templates, models;
    - Claude Code: claude.exe / claude (any claude*.exe), the npm package folder @anthropic-ai, cli.js of that package;
    - certificates and keys: *.pfx, *.p12, *.pem, *.snk, *.key;
    - any executable or script (*.exe, *.msi, *.bat, *.cmd, *.ps1, *.psm1, *.vbs, *.js, *.py, *.sh...): the add-in is a
      set of DLLs, and drawing skills are plain text (CLAUDE.md: "Skill ve chi la chu"). Two exceptions, by exact path:
      AIchatREVIT/pdf/AIchatREVIT.PdfReader.exe (the add-in's own PDF text reader) and
      AIchatREVIT/cad/AIchatREVIT.CadReader.exe (its own DWG / DXF reader).
  It also checks that each version folder has the layout Revit expects (AIchatREVIT.addin + AIchatREVIT/AIchatREVIT.Addin.dll)
  and that AIchatREVIT.Addin.dll of each version was built for the framework build/Revit.props gives that version
  (2024 net48, 2025 and 2026 net8.0, 2027 net10.0): a wrong build in a version folder would not load in that Revit.
  Each version folder must also carry the sample drawing skills (label Default, stage 5) in AIchatREVIT/skills/: exactly
  the skill folders of src/AIchatREVIT.Addin/DefaultSkills, each SKILL.md byte-identical to its source (a stale, missing
  or edited sample skill would be installed and then replace the customer's copy on every reinstall).
  Device management (level 1): no packed file may contain a private key or a Google Sheet link (checked as ASCII and
  UTF-16 text, so string constants inside DLLs are seen too). The web app link and the public key in the add-in DLL are
  there on purpose (docs/quan-ly-thiet-bi/giao-thuc.md section 4.2).
  Folders other than out/Revit<version>/ (for example out/_kiem-tra) are not packed and not checked.
  Exit code 0 = OK, 1 = problem (the reason is printed). Messages are ASCII (Windows PowerShell 5.1 reads files without BOM as ANSI).

.EXAMPLE
  ./installer/check-package.ps1 -OutRoot out
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$OutRoot,
    [string[]]$RevitVersions = @('2024', '2025', '2026', '2027'),
    [string]$DefaultSkillsRoot = (Join-Path (Split-Path -Parent $PSScriptRoot) 'src/AIchatREVIT.Addin/DefaultSkills')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Text that must never be inside a packed file (device management: private key, Sheet link).
$secretMarkers = @('PRIVATE KEY', 'docs.google.com/spreadsheets')

# Matched against the path relative to out/Revit<version>/, with '/' as separator.
$forbiddenPatterns = @(
    @{ Pattern = '(^|/)RevitAPI[^/]*\.dll$'; Reason = 'Autodesk file' },
    @{ Pattern = '(^|/)RevitAPIUI[^/]*\.dll$'; Reason = 'Autodesk file' },
    @{ Pattern = '(^|/)(Revit|Autodesk)[^/]*\.dll$'; Reason = 'Autodesk file' },
    @{ Pattern = '(^|/)AdWindows\.dll$'; Reason = 'Autodesk file' },
    @{ Pattern = '(^|/)UIFramework[^/]*\.dll$'; Reason = 'Autodesk file' },
    @{ Pattern = '\.(rvt|rfa|rte|rft)$'; Reason = 'Revit model, family or template' },
    @{ Pattern = '(^|/)claude(\.exe)?$'; Reason = 'Claude Code file' },
    @{ Pattern = '(^|/)claude[^/]*\.exe$'; Reason = 'Claude Code file' },
    @{ Pattern = '(^|/)@anthropic-ai(/|$)'; Reason = 'Claude Code package' },
    @{ Pattern = '(^|/)node_modules(/|$)'; Reason = 'npm package (Claude Code is never bundled)' },
    @{ Pattern = '\.(pfx|p12|pem|snk|key)$'; Reason = 'certificate or key' },
    @{ Pattern = '\.(exe|msi|msix|com|scr|bat|cmd|ps1|psm1|psd1|vbs|vbe|js|jse|mjs|cjs|wsf|hta|py|pyw|sh|lnk|reg)$'; Reason = 'executable or script' }
)

# The only executables allowed: the two file readers of the project folder feature (PDF text, DWG / DXF), at exactly these places
# in each version folder. Every other executable or script is still refused, and the other rules still apply to this path.
$allowedExecutables = @('AIchatREVIT/pdf/AIchatREVIT.PdfReader.exe', 'AIchatREVIT/cad/AIchatREVIT.CadReader.exe')

# Framework each version must be built for, read from build/Revit.props (the only place that says it).
$revitProps = Join-Path (Split-Path -Parent $PSScriptRoot) 'build/Revit.props'
if (-not (Test-Path -LiteralPath $revitProps -PathType Leaf)) {
    Write-Host "check-package: not found: $revitProps"
    exit 1
}
[xml]$propsXml = Get-Content -LiteralPath $revitProps -Raw
$frameworkOf = @{}
foreach ($group in $propsXml.Project.PropertyGroup) {
    $condition = $group.GetAttribute('Condition')
    $tf = $group.SelectSingleNode('TargetFramework')
    if ($tf -and $condition -match "'\$\(RevitVersion\)' == '(\d{4})'") { $frameworkOf[$Matches[1]] = $tf.InnerText.Trim() }
}

# The TargetFrameworkAttribute text compiled into an assembly for a target framework name (net48, net8.0-windows...).
function Get-FrameworkMarker([string]$targetFramework) {
    if ($targetFramework -eq 'net48') { return '.NETFramework,Version=v4.8' }
    if ($targetFramework -match '^net(\d+)\.(\d+)(-|$)') { return ".NETCoreApp,Version=v$($Matches[1]).$($Matches[2])" }
    return $null
}
$allMarkers = @($frameworkOf.Values | ForEach-Object { Get-FrameworkMarker $_ } | Where-Object { $_ } | Sort-Object -Unique)

$problems = New-Object System.Collections.Generic.List[string]

if (-not (Test-Path -LiteralPath $OutRoot -PathType Container)) {
    Write-Host "check-package: folder not found: $OutRoot"
    exit 1
}
$root = (Resolve-Path -LiteralPath $OutRoot).Path

# Sample skills (label Default): folder name -> SKILL.md hash, read from the source folder the add-in build copies.
if (-not (Test-Path -LiteralPath $DefaultSkillsRoot -PathType Container)) {
    Write-Host "check-package: sample skills folder not found: $DefaultSkillsRoot"
    exit 1
}
$sampleSkills = @{}
foreach ($folder in Get-ChildItem -LiteralPath $DefaultSkillsRoot -Directory) {
    $skillFile = Join-Path $folder.FullName 'SKILL.md'
    if (Test-Path -LiteralPath $skillFile -PathType Leaf) { $sampleSkills[$folder.Name] = (Get-FileHash -LiteralPath $skillFile -Algorithm SHA256).Hash }
}
if ($sampleSkills.Count -eq 0) {
    Write-Host "check-package: no sample skill (<name>/SKILL.md) in $DefaultSkillsRoot"
    exit 1
}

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
    $addinDll = Join-Path (Join-Path $dir 'AIchatREVIT') 'AIchatREVIT.Addin.dll'
    if (-not (Test-Path -LiteralPath $addinDll -PathType Leaf)) {
        $problems.Add("Revit${version}: AIchatREVIT/AIchatREVIT.Addin.dll missing")
    }
    else {
        $expected = if ($frameworkOf.ContainsKey($version)) { Get-FrameworkMarker $frameworkOf[$version] } else { $null }
        if (-not $expected) {
            $problems.Add("Revit${version}: build/Revit.props gives no known TargetFramework for this version")
        }
        else {
            # Latin-1 keeps one char per byte, so the UTF-8 attribute text can be searched as a string.
            $content = [System.Text.Encoding]::GetEncoding(28591).GetString([System.IO.File]::ReadAllBytes($addinDll))
            $found = @($allMarkers | Where-Object { $content.Contains($_) })
            if (($found.Count -ne 1) -or ($found[0] -ne $expected)) {
                $problems.Add("Revit${version}: AIchatREVIT.Addin.dll is not the $($frameworkOf[$version]) build (expected '$expected', found '$($found -join "', '")')")
            }
        }
    }

    # Sample skills: same folders as the source, each SKILL.md identical.
    $skillsDir = Join-Path (Join-Path $dir 'AIchatREVIT') 'skills'
    if (-not (Test-Path -LiteralPath $skillsDir -PathType Container)) {
        $problems.Add("Revit${version}: AIchatREVIT/skills missing (sample skills)")
    }
    else {
        $present = @(Get-ChildItem -LiteralPath $skillsDir -Directory | ForEach-Object { $_.Name })
        foreach ($name in $sampleSkills.Keys) {
            $packed = Join-Path (Join-Path $skillsDir $name) 'SKILL.md'
            if (-not (Test-Path -LiteralPath $packed -PathType Leaf)) {
                $problems.Add("Revit${version}: sample skill missing: AIchatREVIT/skills/$name/SKILL.md")
            }
            elseif ((Get-FileHash -LiteralPath $packed -Algorithm SHA256).Hash -ne $sampleSkills[$name]) {
                $problems.Add("Revit${version}: AIchatREVIT/skills/$name/SKILL.md differs from src/AIchatREVIT.Addin/DefaultSkills (rebuild)")
            }
        }
        foreach ($name in $present) {
            if (-not $sampleSkills.ContainsKey($name)) {
                $problems.Add("Revit${version}: AIchatREVIT/skills/$name is not a sample skill in src/AIchatREVIT.Addin/DefaultSkills (stale build?)")
            }
        }
    }

    # Device management: private keys and Sheet links must never ship (only the owner's Apps Script holds them).
    foreach ($file in Get-ChildItem -LiteralPath $dir -Recurse -File -Force) {
        $bytes = [System.IO.File]::ReadAllBytes($file.FullName)
        $texts = @([System.Text.Encoding]::ASCII.GetString($bytes), [System.Text.Encoding]::Unicode.GetString($bytes))
        foreach ($marker in $secretMarkers) {
            foreach ($text in $texts) {
                if ($text.IndexOf($marker, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
                    $problems.Add("Revit${version}: $($file.Name) contains '$marker' (private key or Sheet link must never be packed)")
                    break
                }
            }
        }
    }

    $base = (Resolve-Path -LiteralPath $dir).Path.TrimEnd('\', '/')
    foreach ($item in Get-ChildItem -LiteralPath $dir -Recurse -Force) {
        $relative = $item.FullName.Substring($base.Length + 1).Replace('\', '/')
        if (-not $item.PSIsContainer) { $total++ }
        foreach ($rule in $forbiddenPatterns) {
            if ($rule.Reason -eq 'executable or script' -and -not $item.PSIsContainer -and $allowedExecutables -contains $relative) { continue }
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

Write-Host "check-package: OK, $total files in $($RevitVersions.Count) Revit version folders, none forbidden, $($sampleSkills.Count) sample skills in each."
exit 0
