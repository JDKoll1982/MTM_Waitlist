<#
.SYNOPSIS
Create the disposable replication output folder.

.DESCRIPTION
Creates Sonicqube_Setup folders and copies bundled scripts, templates, and references. Does not install software or modify machine settings.

.EXAMPLE
Get-Help .\Initialize-ReplicationPackage.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Medium')]
param(
    [string]$DestinationPath = (Join-Path (Get-Location) 'Sonicqube_Setup'),
    [switch]$ReplaceBundledFiles
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$skillRoot = Split-Path -Parent $PSScriptRoot

$directories = @(
    'Installers', 'Configuration/VSCode', 'Configuration/Copilot',
    'Configuration/Serena', 'Configuration/Git', 'Configuration/PowerShell',
    'Configuration/WindowsTerminal', 'Configuration/Other', 'Scripts',
    'References', 'Reports/Source', 'Reports/Destination', 'Logs'
)

if (-not (Test-Path -LiteralPath $DestinationPath)) {
    if ($PSCmdlet.ShouldProcess($DestinationPath, 'Create replication package root')) {
        New-Item -ItemType Directory -Path $DestinationPath -Force | Out-Null
    }
}

foreach ($relative in $directories) {
    $target = Join-Path $DestinationPath $relative
    if (-not (Test-Path -LiteralPath $target)) {
        if ($PSCmdlet.ShouldProcess($target, 'Create package directory')) {
            New-Item -ItemType Directory -Path $target -Force | Out-Null
        }
    }
}

$scriptTarget = Join-Path $DestinationPath 'Scripts'
foreach ($sourceScript in Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.ps1' -File | Where-Object { $_.Name -ne 'Initialize-ReplicationPackage.ps1' }) {
    $target = Join-Path $scriptTarget $sourceScript.Name
    if ((Test-Path -LiteralPath $target) -and -not $ReplaceBundledFiles) {
        Write-Verbose "Keeping existing script: $target"
        continue
    }
    if ($PSCmdlet.ShouldProcess($target, "Copy bundled script $($sourceScript.Name)")) {
        Copy-Item -LiteralPath $sourceScript.FullName -Destination $target -Force:$ReplaceBundledFiles
    }
}

$templateRoot = Join-Path $skillRoot 'templates'
foreach ($template in Get-ChildItem -LiteralPath $templateRoot -File) {
    $targetName = switch ($template.Name) {
        'README.md' { 'README.md' }
        'DOWNLOAD-MANIFEST.csv' { 'DOWNLOAD-MANIFEST.csv' }
        'PACKAGE-PLAN.csv' { 'PACKAGE-PLAN.csv' }
        'CONFIGURATION-MAP.csv' { 'Configuration/configuration-map.csv' }
        'INSTALLERS-README.md' { 'Installers/README.md' }
        'SOURCE-INVENTORY-LOG.md' { 'Logs/SOURCE-INVENTORY-LOG.md' }
        'DOWNLOAD-LOG.md' { 'Logs/DOWNLOAD-LOG.md' }
        default { $template.Name }
    }
    $target = Join-Path $DestinationPath $targetName
    if ((Test-Path -LiteralPath $target) -and -not $ReplaceBundledFiles) { continue }
    if ($PSCmdlet.ShouldProcess($target, "Copy template $($template.Name)")) {
        Copy-Item -LiteralPath $template.FullName -Destination $target -Force:$ReplaceBundledFiles
    }
}

$repositoryRoot = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $skillRoot))
$repositoryInventory = Join-Path $repositoryRoot 'docs/guides/guides-workstation-dev-environment-inventory.md'
$bundledInventory = Join-Path $skillRoot 'references/guides-workstation-dev-environment-inventory.md'
# The tracked docs copy is canonical; the bundled copy is the offline fallback for a relocated skill.
$referenceSource = if (Test-Path -LiteralPath $repositoryInventory) { $repositoryInventory } else { $bundledInventory }
$referenceTarget = Join-Path $DestinationPath 'References/guides-workstation-dev-environment-inventory.md'
if ((Test-Path -LiteralPath $referenceSource) -and ((-not (Test-Path -LiteralPath $referenceTarget)) -or $ReplaceBundledFiles)) {
    if ($PSCmdlet.ShouldProcess($referenceTarget, 'Copy supplied source inventory reference')) {
        Copy-Item -LiteralPath $referenceSource -Destination $referenceTarget -Force:$ReplaceBundledFiles
        Write-Verbose "Source inventory copied from $referenceSource"
    }
}

$technicalReferenceRoot = Join-Path $skillRoot 'references'
$technicalTargetRoot = Join-Path $DestinationPath 'References/Skill-References'
if (-not (Test-Path -LiteralPath $technicalTargetRoot)) {
    if ($PSCmdlet.ShouldProcess($technicalTargetRoot, 'Create technical reference folder')) {
        New-Item -ItemType Directory -Path $technicalTargetRoot -Force | Out-Null
    }
}
foreach ($reference in Get-ChildItem -LiteralPath $technicalReferenceRoot -Filter '*.md' -File | Where-Object { $_.Name -ne 'guides-workstation-dev-environment-inventory.md' }) {
    $referenceTargetPath = Join-Path $technicalTargetRoot $reference.Name
    if ((Test-Path -LiteralPath $referenceTargetPath) -and -not $ReplaceBundledFiles) { continue }
    if ($PSCmdlet.ShouldProcess($referenceTargetPath, "Copy technical reference $($reference.Name)")) {
        Copy-Item -LiteralPath $reference.FullName -Destination $referenceTargetPath -Force:$ReplaceBundledFiles
    }
}

Write-Host "Replication package structure ready: $DestinationPath"
Write-Host 'No software was installed and no system configuration was changed.'
