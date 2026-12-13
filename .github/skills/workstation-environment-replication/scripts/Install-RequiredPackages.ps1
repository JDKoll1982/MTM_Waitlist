<#
.SYNOPSIS
Install explicitly approved missing winget packages.

.DESCRIPTION
Dry-runs by default. Requires -Apply, an approved plan row, a target version, a conservative installed-display-name detection rule, and ShouldProcess confirmation.

.EXAMPLE
Get-Help .\Install-RequiredPackages.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [string]$PlanPath = (Join-Path (Get-Location) 'Sonicqube_Setup/PACKAGE-PLAN.csv'),
    [switch]$Apply
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $PlanPath)) { throw "Package plan not found: $PlanPath" }

function Get-RegistryValue {
    param($Entry, [string]$Name)
    $property = $Entry.PSObject.Properties[$Name]
    if ($property) { return $property.Value }
    return $null
}

function Get-InstalledDisplayNames {
    $roots = @(
        'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*'
    )
    foreach ($root in $roots) {
        if (Test-Path $root) {
            # Strict mode throws on a missing property, and many uninstall keys have no DisplayName.
            Get-ItemProperty -Path $root -ErrorAction SilentlyContinue |
                ForEach-Object { Get-RegistryValue -Entry $_ -Name 'DisplayName' } |
                Where-Object { $_ }
        }
    }
}

$installedNames = @(Get-InstalledDisplayNames)
$winget = Get-Command winget -ErrorAction SilentlyContinue
$results = foreach ($pkg in Import-Csv -LiteralPath $PlanPath) {
    $state = 'Review required'; $detail = ''
    if ([string]$pkg.Approval -ne 'Approved') {
        $state = 'Skipped: not approved'; $detail = 'Set Approval=Approved only after owner approval.'
    } elseif ([string]$pkg.Required -notmatch '^(?i:true|yes|1)$') {
        $state = 'Skipped: not marked required'; $detail = 'Optional/recommended packages are not installed by this helper.'
    } elseif ([string]::IsNullOrWhiteSpace([string]$pkg.PackageId)) {
        $state = 'Manual: package id missing'; $detail = 'Provide the exact winget package id before this row can be applied.'
    } elseif ([string]$pkg.Manager -ne 'winget') {
        $state = 'Manual: unsupported manager'; $detail = 'This helper installs winget packages only; use documented package-specific instructions.'
    } elseif ([string]::IsNullOrWhiteSpace([string]$pkg.Version)) {
        $state = 'Manual: target version missing'; $detail = 'Set an exact version or the explicit value Latest after owner approval; blank must not silently install the current release.'
    } elseif (-not $winget) {
        $state = 'Failed: winget unavailable'; $detail = 'Install/repair winget manually after approval.'
    } elseif ([string]::IsNullOrWhiteSpace([string]$pkg.InstalledDisplayNameRegex)) {
        $state = 'Manual: detection rule missing'; $detail = 'Provide a reviewed installed-display-name regex; the helper will not risk a duplicate install.'
    } elseif ($installedNames | Where-Object { $_ -match [string]$pkg.InstalledDisplayNameRegex }) {
        $state = 'Skipped: already detected'; $detail = 'A matching installed product was found; verify version manually before proceeding.'
    } elseif (-not $Apply) {
        $state = 'Dry run: would install'; $detail = 'No software was changed. Re-run with -Apply after approving the plan.'
    } else {
        $wingetArguments = @('install','--id',[string]$pkg.PackageId,'--exact','--source','winget','--accept-source-agreements','--accept-package-agreements','--disable-interactivity')
        if ([string]$pkg.Version -ne 'Latest') { $wingetArguments += @('--version',[string]$pkg.Version) }
        if ($PSCmdlet.ShouldProcess([string]$pkg.PackageId, 'Install approved winget package')) {
            & winget @wingetArguments
            $exit = $LASTEXITCODE
            if ($exit -eq 0) { $state = 'Install command succeeded'; $detail = 'Run verification separately to confirm the installed version.' }
            else { $state = "Failed: winget exit $exit"; $detail = 'Review winget output; do not blindly retry.' }
        } else {
            $state = 'Not applied'; $detail = 'ShouldProcess declined the operation.'
        }
    }
    [pscustomobject]@{ Package=$pkg.PackageName; PackageId=$pkg.PackageId; Version=$pkg.Version; State=$state; Detail=$detail }
}
$results | Format-Table -AutoSize
if (-not $Apply) { Write-Host 'DRY RUN ONLY. No software was installed. Add -Apply only after reviewing approvals.' }
