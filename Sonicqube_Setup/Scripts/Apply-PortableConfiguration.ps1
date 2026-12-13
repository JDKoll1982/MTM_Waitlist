<#
.SYNOPSIS
Apply reviewed portable configuration templates.

.DESCRIPTION
Dry-runs by default. Requires -Apply and Approved=true map rows, resolves destination paths and template placeholders, makes timestamped backups, and uses ShouldProcess confirmation.

.EXAMPLE
Get-Help .\Apply-PortableConfiguration.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [string]$ConfigurationRoot = (Join-Path (Get-Location) 'Sonicqube_Setup/Configuration'),
    [string]$MapPath = (Join-Path (Get-Location) 'Sonicqube_Setup/Configuration/configuration-map.csv'),
    [switch]$Apply
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $MapPath)) { throw "Configuration map not found: $MapPath" }

function Resolve-DestinationPath {
    param([string]$Value)
    $resolved = $Value
    $resolved = $resolved.Replace('%USERPROFILE%', $env:USERPROFILE)
    $resolved = $resolved.Replace('%APPDATA%', $env:APPDATA)
    $resolved = $resolved.Replace('%LOCALAPPDATA%', $env:LOCALAPPDATA)
    $resolved = $resolved.Replace('%PROGRAMFILES%', $env:ProgramFiles)
    if ($resolved -match '<REVIEW-MANUALLY') { throw 'This map row is marked manual-review-only and cannot be auto-applied.' }
    if ($resolved -match '__[A-Z]+__') { throw "Unresolved destination placeholder in '$Value'." }
    return $resolved
}

function Expand-PortableValue {
    param($Value)
    if ($null -eq $Value) { return $null }
    if ($Value -is [System.Collections.IDictionary]) {
        $expanded = [ordered]@{}
        foreach ($key in $Value.Keys) { $expanded[$key] = Expand-PortableValue -Value $Value[$key] }
        return $expanded
    }
    if ($Value -is [System.Collections.IEnumerable] -and $Value -isnot [string]) {
        $expandedItems = @()
        foreach ($item in $Value) { $expandedItems += ,(Expand-PortableValue -Value $item) }
        return ,$expandedItems
    }
    if ($Value -is [string]) {
        $text = $Value
        $text = $text.Replace('__USERPROFILE__', $env:USERPROFILE)
        $text = $text.Replace('__APPDATA__', $env:APPDATA)
        $text = $text.Replace('__LOCALAPPDATA__', $env:LOCALAPPDATA)
        $text = $text.Replace('__PROGRAMFILES__', $env:ProgramFiles)
        if ($text -match '__[A-Z]+__') { throw "Unresolved portable placeholder in configuration value: $text" }
        return $text
    }
    return $Value
}

function Get-ExpandedTemplateContent {
    param([Parameter(Mandatory)][string]$Path)
    $raw = Get-Content -LiteralPath $Path -Raw -ErrorAction Stop
    if ($Path -match '(?i)\.json\.template$') {
        $parsed = ConvertFrom-Json -InputObject $raw -AsHashtable -Depth 100 -ErrorAction Stop
        $expanded = Expand-PortableValue -Value $parsed
        return ($expanded | ConvertTo-Json -Depth 100)
    }
    $expandedText = $raw
    $expandedText = $expandedText.Replace('__USERPROFILE__', $env:USERPROFILE)
    $expandedText = $expandedText.Replace('__APPDATA__', $env:APPDATA)
    $expandedText = $expandedText.Replace('__LOCALAPPDATA__', $env:LOCALAPPDATA)
    $expandedText = $expandedText.Replace('__PROGRAMFILES__', $env:ProgramFiles)
    if ($expandedText -match '__[A-Z]+__') { throw "Unresolved portable placeholder in text template '$Path'." }
    return $expandedText
}

$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$results = foreach ($row in Import-Csv -LiteralPath $MapPath) {
    $source = Join-Path $ConfigurationRoot ([string]$row.SourceRelativePath)
    $status = ''; $target = ''
    if ([string]$row.Approved -ne 'true') {
        $status = 'Skipped: not approved'
    } elseif ([string]$row.Action -notin @('ReplaceWithBackup','CopyWithBackup')) {
        $status = 'Manual: action must be reviewed';
    } elseif (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
        $status = 'Failed: source template missing'
    } elseif ([string]::IsNullOrWhiteSpace([string]$row.DestinationPath)) {
        $status = 'Failed: destination missing'
    } else {
        try {
            $target = Resolve-DestinationPath -Value ([string]$row.DestinationPath)
            if (-not $Apply) {
                $status = "Dry run: would copy to $target"
            } elseif ($PSCmdlet.ShouldProcess($target, 'Apply reviewed portable configuration (backup existing file first)')) {
                $parent = Split-Path -Parent $target
                if (-not (Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
                if (Test-Path -LiteralPath $target) {
                    $backup = "$target.bak.$timestamp"
                    Copy-Item -LiteralPath $target -Destination $backup -ErrorAction Stop
                }
                $expandedContent = Get-ExpandedTemplateContent -Path $source
                Set-Content -LiteralPath $target -Value $expandedContent -Encoding utf8 -ErrorAction Stop
                $status = 'Applied with backup if target existed'
            } else {
                $status = 'Not applied: ShouldProcess declined'
            }
        } catch { $status = "Failed: $($_.Exception.Message)" }
    }
    [pscustomobject]@{ Source=$source; Destination=$target; Status=$status }
}
$results | Format-Table -AutoSize
if (-not $Apply) { Write-Host 'DRY RUN ONLY. No configuration files were copied. Use -Apply only after reviewing every row.' }
