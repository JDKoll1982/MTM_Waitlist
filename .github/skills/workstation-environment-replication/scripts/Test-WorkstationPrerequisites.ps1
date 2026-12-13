<#
.SYNOPSIS
Check development prerequisites and local SonarQube reachability.

.DESCRIPTION
Checks selected executable availability, Python/PyMuPDF, and the localhost SonarQube status endpoint. Performs read-only checks and writes a report.

.EXAMPLE
Get-Help .\Test-WorkstationPrerequisites.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Low')]
param(
    [string]$OutputPath = (Join-Path (Get-Location) 'Sonicqube_Setup/Reports/Destination/prerequisite-checks.csv'),
    [switch]$IncludeOptional
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$tools = @(
    @{Name='PowerShell 7';Command='pwsh';Required=$true},
    @{Name='.NET SDK';Command='dotnet';Required=$true},
    @{Name='Git';Command='git';Required=$true},
    @{Name='GitHub CLI';Command='gh';Required=$false},
    @{Name='Visual Studio Code';Command='code';Required=$false},
    @{Name='Node.js';Command='node';Required=$false},
    @{Name='npm';Command='npm';Required=$false},
    @{Name='NVM for Windows';Command='nvm';Required=$false},
    @{Name='Python';Command='python';Required=$true},
    @{Name='uv';Command='uv';Required=$false},
    @{Name='Pandoc';Command='pandoc';Required=$false},
    @{Name='Typst';Command='typst';Required=$false},
    @{Name='MySQL client';Command='mysql';Required=$false},
    @{Name='Docker';Command='docker';Required=$false},
    @{Name='WSL';Command='wsl';Required=$false},
    @{Name='Java';Command='java';Required=$false},
    @{Name='GitHub Copilot CLI';Command='copilot';Required=$false},
    @{Name='Spec Kit';Command='specify';Required=$false},
    @{Name='CSharpier';Command='csharpier';Required=$false},
    @{Name='Mermaid CLI';Command='mmdc';Required=$false},
    @{Name='SonarScanner for .NET';Command='dotnet-sonarscanner';Required=$false},
    @{Name='.NET coverage';Command='dotnet-coverage';Required=$false},
    @{Name='WinGet';Command='winget';Required=$false}
)
$results = foreach ($tool in $tools) {
    if (-not $IncludeOptional -and -not $tool.Required) { continue }
    $resolved = Get-Command $tool.Command -ErrorAction SilentlyContinue | Select-Object -First 1
    $version = ''
    if ($resolved) {
        try {
            $version = (& $resolved.Source --version 2>&1 | Out-String).Trim()
            if ($LASTEXITCODE -ne 0) { $version = "Available; version command exit $LASTEXITCODE" }
        } catch { $version = 'Available; version probe failed' }
    }
    [pscustomobject]@{ Tool=$tool.Name; Command=$tool.Command; Required=$tool.Required; Available=[bool]$resolved; Path=if ($resolved) {$resolved.Source} else {''}; VersionProbe=$version }
}
$pythonCheck = $null
$pythonCommand = Get-Command python -ErrorAction SilentlyContinue | Select-Object -First 1
if ($pythonCommand) {
    $pythonCheck = (& $pythonCommand.Source -c "import sys; print(sys.version); print(sys.executable)" 2>&1 | Out-String).Trim()
}
$pymupdfCheck = 'Not checked'
if ($pythonCommand) {
    & $pythonCommand.Source -c 'import pymupdf; print(getattr(pymupdf,"__version__","installed"))' 2>$null | Out-Null
    $pymupdfCheck = if ($LASTEXITCODE -eq 0) { 'Import succeeded' } else { 'Import failed or package missing' }
}
$sonarTcp = Test-NetConnection -ComputerName 'localhost' -Port 9000 -WarningAction SilentlyContinue -InformationLevel Quiet -ErrorAction SilentlyContinue
$sonarHttp = 'Not checked'
try {
    $sonarResponse = Invoke-WebRequest -Uri 'http://localhost:9000/api/system/status' -Method Get -TimeoutSec 5 -ErrorAction Stop
    $sonarHttp = "HTTP $([int]$sonarResponse.StatusCode)"
} catch { $sonarHttp = "Unavailable: $($_.Exception.Message)" }
$results += [pscustomobject]@{ Tool='PyMuPDF import'; Command='python'; Required=$false; Available=($pymupdfCheck -eq 'Import succeeded'); Path=''; VersionProbe=$pymupdfCheck }
$results += [pscustomobject]@{ Tool='SonarQube localhost:9000 TCP'; Command='Test-NetConnection'; Required=$false; Available=[bool]$sonarTcp; Path='localhost:9000'; VersionProbe=[string]$sonarTcp }
$results += [pscustomobject]@{ Tool='SonarQube status endpoint'; Command='Invoke-WebRequest'; Required=$false; Available=($sonarHttp -like 'HTTP 200*'); Path='http://localhost:9000/api/system/status'; VersionProbe=$sonarHttp }
$directory = Split-Path -Parent $OutputPath
if (-not (Test-Path -LiteralPath $directory)) { if ($PSCmdlet.ShouldProcess($directory, 'Create prerequisite report directory')) { New-Item -ItemType Directory -Path $directory -Force | Out-Null } }
if ($PSCmdlet.ShouldProcess($OutputPath, 'Write prerequisite verification report')) { $results | Export-Csv -LiteralPath $OutputPath -NoTypeInformation -Encoding utf8 }
$results | Format-Table -AutoSize
Write-Host "Python interpreter: $pythonCheck"
Write-Host "PyMuPDF: $pymupdfCheck"
Write-Host "SonarQube localhost:9000 TCP: $sonarTcp"
Write-Host "SonarQube status endpoint: $sonarHttp"
