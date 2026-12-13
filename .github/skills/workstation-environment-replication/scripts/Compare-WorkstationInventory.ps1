<#
.SYNOPSIS
Compare source and destination inventory reports.

.DESCRIPTION
Compares installed application display names/versions, VS Code extensions, and .NET SDK presence. Matching is a first-pass report and requires human review for renamed products.

.EXAMPLE
Get-Help .\Compare-WorkstationInventory.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Low')]
param(
    [Parameter(Mandatory)][string]$SourceInventoryPath,
    [Parameter(Mandatory)][string]$DestinationInventoryPath,
    [string]$OutputDirectory = (Join-Path (Get-Location) 'Sonicqube_Setup/Reports/Destination/Comparison')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath $SourceInventoryPath -Raw | ConvertFrom-Json -Depth 100
$destination = Get-Content -LiteralPath $DestinationInventoryPath -Raw | ConvertFrom-Json -Depth 100

$sourceExt = @($source.VSCodeExtensions)
$destExt = @($destination.VSCodeExtensions)
$rows = [System.Collections.Generic.List[object]]::new()
foreach ($app in $source.InstalledSoftware) {
    $match = @($destination.InstalledSoftware | Where-Object { $_.DisplayName -eq $app.DisplayName })
    if (-not $match) {
        $rows.Add([pscustomobject]@{Type='Application';Name=$app.DisplayName;SourceVersion=$app.DisplayVersion;DestinationVersion='';Status='Missing or not detected'})
    } else {
        $versions = ($match | ForEach-Object DisplayVersion) -join '; '
        $exactVersion = [bool](@($match | Where-Object { [string]$_.DisplayVersion -eq [string]$app.DisplayVersion }).Count -gt 0)
        $state = if ($exactVersion) { 'Version match' } else { 'Version differs; review compatibility' }
        $rows.Add([pscustomobject]@{Type='Application';Name=$app.DisplayName;SourceVersion=$app.DisplayVersion;DestinationVersion=$versions;Status=$state})
    }
}
foreach ($extension in $sourceExt) {
    if ($extension -notin $destExt) { $rows.Add([pscustomobject]@{Type='VS Code extension';Name=$extension;SourceVersion=$extension;DestinationVersion='';Status='Missing or different version'}) }
}
foreach ($extension in $destExt) {
    if ($extension -notin $sourceExt) { $rows.Add([pscustomobject]@{Type='VS Code extension';Name=$extension;SourceVersion='';DestinationVersion=$extension;Status='Destination-only extension'}) }
}
foreach ($sdk in @($source.Commands.dotnetSdks.Output -split "`r?`n" | Where-Object { $_.Trim() })) {
    $destSdkText = [string]$destination.Commands.dotnetSdks.Output
    $state = if ($destSdkText -match [regex]::Escape($sdk.Trim())) { 'Present' } else { 'Missing' }
    $rows.Add([pscustomobject]@{Type='.NET SDK';Name=$sdk.Trim();SourceVersion=$sdk.Trim();DestinationVersion='';Status=$state})
}
if (-not (Test-Path -LiteralPath $OutputDirectory)) { if ($PSCmdlet.ShouldProcess($OutputDirectory, 'Create comparison report directory')) { New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null } }
$reportPath = Join-Path $OutputDirectory 'inventory-comparison.csv'
if ($PSCmdlet.ShouldProcess($reportPath, 'Write workstation inventory comparison')) { $rows | Export-Csv -LiteralPath $reportPath -NoTypeInformation -Encoding utf8 }
$rows | Format-Table -AutoSize
