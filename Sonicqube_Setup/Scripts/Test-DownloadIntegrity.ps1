<#
.SYNOPSIS
Recheck download manifest files.

.DESCRIPTION
Verifies local installer file existence, byte size, SHA-256, and Authenticode status against the CSV manifest. Package-manager-only rows are marked not applicable.

.EXAMPLE
Get-Help .\Test-DownloadIntegrity.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Low')]
param(
    [string]$ManifestPath = (Join-Path (Get-Location) 'Sonicqube_Setup/DOWNLOAD-MANIFEST.csv'),
    [string]$InstallerDirectory = (Join-Path (Get-Location) 'Sonicqube_Setup/Installers'),
    [string]$ReportPath = (Join-Path (Get-Location) 'Sonicqube_Setup/Reports/download-integrity-check.csv')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $ManifestPath)) { throw "Manifest not found: $ManifestPath" }
$results = foreach ($item in Import-Csv -LiteralPath $ManifestPath) {
    $name = [string]$item.LocalFile
    $safeName = [IO.Path]::GetFileName($name)
    $path = if ($safeName) { Join-Path $InstallerDirectory $safeName } else { '' }
    $exists = $false
    if ($safeName) { $exists = Test-Path -LiteralPath $path -PathType Leaf }
    $actualHash = ''; $actualBytes = 0L; $hashMatches = $false; $signature = 'NotChecked'; $signer = ''
    if ($exists) {
        $file = Get-Item -LiteralPath $path
        $actualBytes = $file.Length
        $actualHash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
        $hashMatches = $actualHash -eq ([string]$item.SHA256).ToUpperInvariant()
        $auth = Get-AuthenticodeSignature -LiteralPath $path -ErrorAction SilentlyContinue
        if ($auth) { $signature = [string]$auth.Status; if ($auth.SignerCertificate) { $signer = $auth.SignerCertificate.Subject } }
    }
    [pscustomobject]@{
        Product=$item.Product; File=$safeName; Exists=$exists; SizeBytes=$actualBytes
        ManifestSizeBytes=$item.FileSizeBytes; SizeMatches=if (-not $safeName) { $null } else { $actualBytes -eq [long]$item.FileSizeBytes }
        ActualSHA256=$actualHash; HashMatches=$hashMatches; SignatureStatus=$signature; Publisher=$signer
        ManifestValidationStatus=$item.ValidationStatus
        IntegrityStatus=if (-not $safeName) { 'Not applicable: package-manager entry' } elseif (-not $exists) { 'Failed: missing' } elseif (-not $hashMatches) { 'Failed: hash mismatch' } elseif ($actualBytes -ne [long]$item.FileSizeBytes) { 'Failed: size mismatch' } else { 'Passed: file integrity' }
    }
}
$reportDir = Split-Path -Parent $ReportPath
if (-not (Test-Path -LiteralPath $reportDir)) { New-Item -ItemType Directory -Path $reportDir -Force | Out-Null }
$results | Export-Csv -LiteralPath $ReportPath -NoTypeInformation -Encoding utf8
$results
