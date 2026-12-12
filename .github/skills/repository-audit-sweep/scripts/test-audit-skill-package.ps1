#requires -Version 5.1
<#
.SYNOPSIS
    Validates the repository-audit-sweep skill package structure and PowerShell syntax.
.DESCRIPTION
    Uses the PowerShell parser without executing scripts. Checks required skill documents,
    then parses every .ps1 file under the skill directory and reports syntax errors.
#>
[CmdletBinding()]
param([string]$SkillDirectory = (Split-Path -Parent $PSScriptRoot))

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $SkillDirectory).Path
$requiredFiles = @(
    'SKILL.md',
    'references\report-template.md',
    'references\scripts.md',
    'scripts\windows-display-state.ps1',
    'scripts\new-audit-run.ps1',
    'scripts\record-display-checkpoint.ps1',
    'scripts\compare-repository-inventory.ps1',
    'scripts\restore-audit-windows-state.ps1',
    'scripts\capture-window-evidence.ps1',
    'scripts\test-audit-report.ps1',
    'scripts\test-audit-skill-package.ps1'
)
$errors = New-Object 'System.Collections.Generic.List[string]'
foreach ($relative in $requiredFiles) {
    $path = Join-Path $root $relative
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { $errors.Add("Missing required file: $relative") }
}

$skillTextPath = Join-Path $root 'SKILL.md'
if (Test-Path -LiteralPath $skillTextPath) {
    $skillText = [IO.File]::ReadAllText($skillTextPath)
    if (-not $skillText.StartsWith("---`r`n") -and -not $skillText.StartsWith("---`n")) {
        $errors.Add('SKILL.md must begin with YAML front matter (---).')
    }
    if ($skillText -notmatch '(?m)^name:\s*["'']?repository-audit-sweep') {
        $errors.Add('SKILL.md front matter is missing the expected name.')
    }
}

$scriptFiles = @(Get-ChildItem -LiteralPath (Join-Path $root 'scripts') -Filter '*.ps1' -File -Recurse -ErrorAction Stop)
foreach ($file in $scriptFiles) {
    $tokens = $null
    $parseErrors = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$tokens, [ref]$parseErrors)
    foreach ($parseError in @($parseErrors)) {
        $errors.Add("PowerShell syntax error in $($file.Name) at $($parseError.Extent.StartLineNumber):$($parseError.Extent.StartColumnNumber): $($parseError.Message)")
    }
}

if ($errors.Count -gt 0) {
    [Console]::Error.WriteLine("FAIL: Skill package validation found {0} issue(s):", $errors.Count)
    foreach ($item in $errors) { [Console]::Error.WriteLine(' - ' + $item) }
    exit 1
}

Write-Output "PASS: Skill package structure and PowerShell parser checks passed."
Write-Output "Parsed $($scriptFiles.Count) PowerShell script(s). No scripts were executed."
exit 0
