#requires -Version 5.1
<#
.SYNOPSIS
    Records the current display/accessibility state as a named audit checkpoint.
.DESCRIPTION
    Calls windows-display-state.ps1 -Action show in a child PowerShell process and writes
    the returned snapshot under <RunDirectory>\display-checkpoints. It does not change
    any Windows setting and never overwrites the original baseline snapshot.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RunDirectory,
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9][A-Za-z0-9._-]{0,59}$')][string]$Label,
    [string]$Notes = '',
    [string]$StateScriptPath = (Join-Path $PSScriptRoot 'windows-display-state.ps1'),
    [string]$PowerShellPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$run = (Resolve-Path -LiteralPath $RunDirectory).Path
if (-not (Test-Path -LiteralPath $run -PathType Container)) { throw "RunDirectory is not a folder: $RunDirectory" }
$stateScript = (Resolve-Path -LiteralPath $StateScriptPath).Path

if ([string]::IsNullOrWhiteSpace($PowerShellPath)) {
    $preferredName = if ($PSVersionTable.PSEdition -eq 'Core') { 'pwsh.exe' } else { 'powershell.exe' }
    $resolved = Get-Command $preferredName -ErrorAction SilentlyContinue
    if ($null -eq $resolved) {
        $fallbackName = if ($preferredName -eq 'pwsh.exe') { 'powershell.exe' } else { 'pwsh.exe' }
        $resolved = Get-Command $fallbackName -ErrorAction SilentlyContinue
    }
    if ($null -eq $resolved) { throw 'Could not locate pwsh.exe or powershell.exe.' }
    $PowerShellPath = $resolved.Source
}
if (-not (Test-Path -LiteralPath $PowerShellPath -PathType Leaf)) {
    $command = Get-Command $PowerShellPath -ErrorAction SilentlyContinue
    if ($null -eq $command) { throw "PowerShell executable not found: $PowerShellPath" }
    $PowerShellPath = $command.Source
}

$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$checkpointDirectory = Join-Path $run 'display-checkpoints'
$null = New-Item -ItemType Directory -Path $checkpointDirectory -Force
$baseName = "$Label-$timestamp"
$statePath = Join-Path $checkpointDirectory "$baseName.json"
$metaPath = Join-Path $checkpointDirectory "$baseName.meta.json"
if ((Test-Path -LiteralPath $statePath) -or (Test-Path -LiteralPath $metaPath)) {
    throw "Checkpoint path already exists; refusing to overwrite: $baseName"
}

$childOutput = @(& $PowerShellPath -NoLogo -NoProfile -NonInteractive -File $stateScript -Action show 2>&1)
$childExitCode = $LASTEXITCODE
if ($childExitCode -ne 0) {
    $details = ($childOutput | ForEach-Object { [string]$_ }) -join [Environment]::NewLine
    throw "Display checkpoint capture failed (exit $childExitCode). $details"
}

$json = ($childOutput | ForEach-Object { [string]$_ }) -join [Environment]::NewLine
try { $state = ConvertFrom-Json -InputObject $json -ErrorAction Stop }
catch { throw "The display-state script returned invalid JSON: $($_.Exception.Message)" }
if ($null -eq $state -or $null -eq $state.Displays) { throw 'The display-state script returned an incomplete snapshot.' }

$utf8 = [System.Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText($statePath, $json, $utf8)

function Get-SnapshotValue {
    param([object]$Snapshot, [string]$Id)
    if ($null -eq $Snapshot.RegistryValues) { return $null }
    $entry = @($Snapshot.RegistryValues | Where-Object { $_.Id -eq $Id } | Select-Object -First 1)
    if ($entry.Count -eq 0 -or -not $entry[0].Snapshot.Exists) { return $null }
    return $entry[0].Snapshot.Value
}

$displaySummary = @($state.Displays | ForEach-Object {
    '{0}:{1}x{2}@{3}Hz/{4}bpp{5}' -f $_.DeviceName, $_.Width, $_.Height, $_.Frequency, $_.BitsPerPel, $(if ($_.IsPrimary) { ' [primary]' } else { '' })
}) -join '; '
$hcFlags = if ($null -ne $state.HighContrastLive) { [uint32]$state.HighContrastLive.Flags } elseif ($null -ne $state.HighContrast) { [uint32]$state.HighContrast.Flags } else { 0 }
$hcEnabled = (($hcFlags -band 1) -ne 0)
$hcScheme = if ($null -ne $state.HighContrastLive) { $state.HighContrastLive.Scheme } else { $state.HighContrast.HighContrastScheme }
$scaleFields = 'AppliedDpi={0}; LogPixels={1}; Win8DpiScaling={2}' -f `
    (Get-SnapshotValue -Snapshot $state -Id 'AppliedDpi'),
    (Get-SnapshotValue -Snapshot $state -Id 'LogPixels'),
    (Get-SnapshotValue -Snapshot $state -Id 'Win8DpiScaling')

if ($state.SchemaVersion -ge 3) {
    $textScaleValue = Get-SnapshotValue -Snapshot $state -Id 'TextScaleFactor'
    $appThemeValue = Get-SnapshotValue -Snapshot $state -Id 'AppsUseLightTheme'
    $systemThemeValue = Get-SnapshotValue -Snapshot $state -Id 'SystemUsesLightTheme'
    $minAnimateValue = Get-SnapshotValue -Snapshot $state -Id 'MinAnimate'
}
else {
    $textScaleValue = $state.TextScaleFactor
    $appThemeValue = $state.AppsUseLightTheme
    $systemThemeValue = $state.SystemUsesLightTheme
    $minAnimateValue = $state.MinAnimate
}
$meta = [pscustomobject]@{
    Label = $Label
    CapturedAt = (Get-Date).ToString('o')
    Notes = $Notes
    StateFile = $statePath
    SchemaVersion = $state.SchemaVersion
    DisplaySummary = $displaySummary
    DpiRegistryValues = $scaleFields
    TextScaleFactor = $textScaleValue
    AppsUseLightTheme = $appThemeValue
    SystemUsesLightTheme = $systemThemeValue
    HighContrastEnabled = $hcEnabled
    HighContrastScheme = $hcScheme
    MinAnimate = $minAnimateValue
}
[IO.File]::WriteAllText($metaPath, (ConvertTo-Json -InputObject $meta -Depth 8), $utf8)

$indexPath = Join-Path $checkpointDirectory 'index.csv'
$csvRow = [pscustomobject]@{
    Label = $Label
    CapturedAt = $meta.CapturedAt
    DisplaySummary = $displaySummary
    DpiRegistryValues = $scaleFields
    TextScaleFactor = $meta.TextScaleFactor
    AppsUseLightTheme = $meta.AppsUseLightTheme
    SystemUsesLightTheme = $meta.SystemUsesLightTheme
    HighContrastEnabled = $hcEnabled
    HighContrastScheme = $hcScheme
    MinAnimate = $meta.MinAnimate
    StateFile = $statePath
    Notes = $Notes
}
if (Test-Path -LiteralPath $indexPath) {
    $existing = @(Import-Csv -LiteralPath $indexPath)
    @($existing + $csvRow) | Export-Csv -LiteralPath $indexPath -NoTypeInformation -Encoding UTF8
}
else {
    @($csvRow) | Export-Csv -LiteralPath $indexPath -NoTypeInformation -Encoding UTF8
}

Write-Output "Captured display checkpoint '$Label'."
Write-Output "Snapshot: $statePath"
Write-Output "Summary:  $metaPath"
Write-Output "Index:    $indexPath"
Write-Output 'No Windows settings were changed. This checkpoint is evidence only; restore from the original windows-state-baseline.json.'
