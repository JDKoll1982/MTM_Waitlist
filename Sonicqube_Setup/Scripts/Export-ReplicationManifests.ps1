<#
.SYNOPSIS
Export JSON download manifest and SHA-256 package list.

.DESCRIPTION
Converts DOWNLOAD-MANIFEST.csv to JSON and calculates SHA-256 for all package files except SHA256SUMS.txt itself.

.EXAMPLE
Get-Help .\Export-ReplicationManifests.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Low')]
param([string]$PackageRoot = (Join-Path (Get-Location) 'Sonicqube_Setup'))

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $PackageRoot -PathType Container)) { throw "Package root not found: $PackageRoot" }
$csvPath = Join-Path $PackageRoot 'DOWNLOAD-MANIFEST.csv'
$jsonPath = Join-Path $PackageRoot 'DOWNLOAD-MANIFEST.json'
if (Test-Path -LiteralPath $csvPath) {
    $entries = @(Import-Csv -LiteralPath $csvPath)
    if ($PSCmdlet.ShouldProcess($jsonPath, 'Export download manifest as JSON')) {
        # An empty manifest still produces a valid JSON array; an empty pipeline would write no file at all.
        $json = if ($entries.Count -gt 0) { $entries | ConvertTo-Json -Depth 8 -AsArray } else { '[]' }
        Set-Content -LiteralPath $jsonPath -Value $json -Encoding utf8
    }
}
$hashPath = Join-Path $PackageRoot 'SHA256SUMS.txt'
$hashPathFull = [IO.Path]::GetFullPath($hashPath)
$hashLines = foreach ($file in Get-ChildItem -LiteralPath $PackageRoot -File -Recurse | Where-Object { $_.FullName -ne $hashPathFull } | Sort-Object FullName) {
    $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $relative = [IO.Path]::GetRelativePath($PackageRoot, $file.FullName).Replace('\','/')
    "$hash  $relative"
}
if ($PSCmdlet.ShouldProcess($hashPath, 'Write SHA-256 checksums for package files')) {
    $hashLines | Set-Content -LiteralPath $hashPath -Encoding utf8
}
Write-Host "Manifest and package checksums exported under $PackageRoot"
