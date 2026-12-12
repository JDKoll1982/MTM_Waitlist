[CmdletBinding()]
param(
    [string]$SkillRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'
$failures = New-Object System.Collections.Generic.List[string]

$requiredFiles = @(
    'SKILL.md',
    'scripts\Export-SonarQubeFindings.ps1',
    'scripts\Save-SonarQubeAuditToken.ps1',
    'references\sonarqube-web-api.md',
    'references\mtm-waitlist-profile.md',
    'references\remediation-playbook.md'
)

foreach ($relative in $requiredFiles) {
    $path = Join-Path $SkillRoot $relative
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) {
        [void]$failures.Add("Missing required file: $relative")
    }
}

$skillPath = Join-Path $SkillRoot 'SKILL.md'
if (Test-Path $skillPath) {
    $skill = Get-Content -LiteralPath $skillPath -Raw
    foreach ($requiredPhrase in @(
        'askUser',
        'Browse',
        'Preserve the working tree',
        'Never hide findings',
        'Definition of done',
        'MQR'
    )) {
        if ($skill -notmatch [regex]::Escape($requiredPhrase)) {
            [void]$failures.Add("SKILL.md is missing required safeguard/topic: $requiredPhrase")
        }
    }
}

$scriptPath = Join-Path $SkillRoot 'scripts\Export-SonarQubeFindings.ps1'
if (Test-Path $scriptPath) {
    $scriptText = Get-Content -LiteralPath $scriptPath -Raw
    foreach ($requiredPattern in @(
        'Authorization\s*=\s*"Bearer',
        '/api/issues/search',
        '/api/qualitygates/project_status',
        'ConvertTo-SecureString',
        'ZeroFreeBSTR',
        '10,000',
        'Export-Csv'
    )) {
        if ($scriptText -notmatch $requiredPattern) {
            [void]$failures.Add("Exporter is missing required behavior/pattern: $requiredPattern")
        }
    }
    if ($scriptText -match '(?i)(sonar\.token=|sqp_[a-z0-9]{20,})') {
        [void]$failures.Add('Exporter must not contain a hard-coded scanner token or secret literal.')
    }
}

$saveTokenPath = Join-Path $SkillRoot 'scripts\Save-SonarQubeAuditToken.ps1'
if (Test-Path $saveTokenPath) {
    $saveTokenText = Get-Content -LiteralPath $saveTokenPath -Raw
    foreach ($requiredPattern in @('Read-Host.*AsSecureString', 'ConvertFrom-SecureString', 'icacls.exe.*TokenPath', 'ConvertTo-SecureString')) {
        if ($saveTokenText -notmatch $requiredPattern) {
            [void]$failures.Add("Token-storage helper is missing required behavior: $requiredPattern")
        }
    }
    if ($saveTokenText -match '(?i)sqp_[a-z0-9]{20,}') {
        [void]$failures.Add('Token-storage helper must not contain a hard-coded token.')
    }
}

if ($failures.Count -gt 0) {
    Write-Host 'Skill package validation FAILED:' -ForegroundColor Red
    $failures | ForEach-Object { Write-Host " - $_" }
    exit 1
}

Write-Host 'Skill package validation PASSED.' -ForegroundColor Green
Write-Host ("Validated {0} required files and safety checks." -f $requiredFiles.Count)
