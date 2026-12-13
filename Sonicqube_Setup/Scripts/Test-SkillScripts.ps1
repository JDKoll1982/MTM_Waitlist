<#
.SYNOPSIS
Parse-check PowerShell scripts without executing them.

.DESCRIPTION
Uses the PowerShell language parser to identify syntax errors in .ps1 files. Does not execute scripts or change system settings.

.EXAMPLE
Get-Help .\Test-SkillScripts.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding()]
param([string]$ScriptsDirectory = $PSScriptRoot)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$parseResults = foreach ($file in Get-ChildItem -LiteralPath $ScriptsDirectory -Filter '*.ps1' -File) {
    $tokens = $null; $errors = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$tokens, [ref]$errors)
    [pscustomobject]@{
        File = $file.Name
        Parsed = ($errors.Count -eq 0)
        Errors = ($errors | ForEach-Object { "Line $($_.Extent.StartLineNumber): $($_.Message)" }) -join ' | '
    }
}
$parseResults | Format-Table -AutoSize
$failed = @($parseResults | Where-Object { -not $_.Parsed })
if ($failed.Count -gt 0) { throw "$($failed.Count) PowerShell script(s) failed parser validation." }
Write-Host "PowerShell parser validation passed for $($parseResults.Count) scripts. (No script was executed.)"
