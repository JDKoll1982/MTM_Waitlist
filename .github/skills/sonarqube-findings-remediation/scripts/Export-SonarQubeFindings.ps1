[CmdletBinding()]
param(
    [string]$ServerUrl = 'http://localhost:9000',
    [string]$ProjectKey = 'MTM_Waitlist',
    [string]$TokenPath = (Join-Path $env:LOCALAPPDATA 'SonarQube\Secrets\MTM_Waitlist_Audit.dpapi'),
    [string]$OutputRoot = (Join-Path $env:LOCALAPPDATA 'SonarQube\Reports'),
    [ValidateRange(1, 500)][int]$PageSize = 500
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function ConvertTo-EncodedQuery {
    param([hashtable]$Values)
    $parts = foreach ($key in $Values.Keys) {
        if ($null -ne $Values[$key] -and [string]$Values[$key] -ne '') {
            '{0}={1}' -f [Uri]::EscapeDataString([string]$key), [Uri]::EscapeDataString([string]$Values[$key])
        }
    }
    return ($parts -join '&')
}

function Invoke-SonarGet {
    param(
        [Parameter(Mandatory)][string]$Uri,
        [Parameter(Mandatory)][hashtable]$Headers
    )
    try {
        return Invoke-RestMethod -Uri $Uri -Method Get -Headers $Headers -TimeoutSec 60 -ErrorAction Stop
    }
    catch {
        $statusCode = $null
        if ($_.Exception.Response -and $_.Exception.Response.StatusCode) {
            $statusCode = [int]$_.Exception.Response.StatusCode
        }
        switch ($statusCode) {
            401 { throw 'SonarQube returned HTTP 401. The audit User token may be invalid, expired, or incorrectly stored. Token contents were not displayed.' }
            403 { throw 'SonarQube returned HTTP 403. The audit user needs Browse permission on this project. Do not substitute a system administrator token.' }
            503 { throw 'SonarQube returned HTTP 503. Issue indexing may still be running. Wait for the Compute Engine task to finish, then retry once.' }
            default { throw ('SonarQube GET failed (HTTP {0}): {1}' -f $statusCode, $_.Exception.Message) }
        }
    }
}

function ConvertTo-MarkdownCell {
    param([AllowNull()][object]$Value)
    if ($null -eq $Value) { return '' }
    $text = [string]$Value
    $text = $text -replace '[\r\n]+', ' '
    $text = $text -replace '\|', '\|'
    return $text.Trim()
}

function Get-IssueImpactText {
    param([object]$Issue)
    if ($Issue.impacts) {
        $items = foreach ($impact in $Issue.impacts) {
            '{0}:{1}' -f $impact.softwareQuality, $impact.severity
        }
        return ($items -join ', ')
    }
    if ($Issue.severity) { return ('Legacy severity: {0}' -f $Issue.severity) }
    return 'Not provided by API'
}

$normalizedServer = $ServerUrl.TrimEnd('/')
if ($normalizedServer -notmatch '^https?://') {
    throw 'ServerUrl must be an absolute HTTP or HTTPS URL.'
}
if (!(Test-Path -LiteralPath $TokenPath -PathType Leaf)) {
    throw "Audit token file not found: $TokenPath. Create a separate User-type token with project Browse permission, encrypt it with Windows DPAPI, and retry. Do not use the scanner-only Project Analysis token unless it has Browse permission."
}

# DPAPI CurrentUser decryption: this file must have been created by the same Windows user on this machine.
$encryptedToken = [IO.File]::ReadAllText($TokenPath).Trim()
if ([string]::IsNullOrWhiteSpace($encryptedToken)) {
    throw 'Audit token file is empty.'
}
$secureToken = $null
$tokenBstr = [IntPtr]::Zero
$plainToken = $null
$headers = $null

try {
    $secureToken = ConvertTo-SecureString -String $encryptedToken
    $tokenBstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureToken)
    $plainToken = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($tokenBstr)
    if ([string]::IsNullOrWhiteSpace($plainToken)) { throw 'Decrypted audit token is empty.' }

    $headers = @{ Authorization = "Bearer $plainToken" }

    $version = Invoke-SonarGet -Uri "$normalizedServer/api/server/version" -Headers $headers
    Write-Host "Connected to SonarQube Server $version"
    Write-Host "Project key: $ProjectKey"
    Write-Host 'Credential: DPAPI-decrypted in memory; token value will not be printed.'

    $allIssues = New-Object System.Collections.Generic.List[object]
    $page = 1
    $total = $null
    $ceilingReached = $false

    do {
        $query = ConvertTo-EncodedQuery @{ componentKeys = $ProjectKey; p = $page; ps = $PageSize }
        $uri = "$normalizedServer/api/issues/search?$query"
        $response = Invoke-SonarGet -Uri $uri -Headers $headers

        if ($null -eq $total -and $response.paging) {
            $total = [int]$response.paging.total
        }

        foreach ($issue in @($response.issues)) { [void]$allIssues.Add($issue) }
        Write-Host ('Retrieved page {0}: {1} issues (running total {2}/{3})' -f $page, @($response.issues).Count, $allIssues.Count, $total)

        if ($allIssues.Count -ge 10000 -and $total -gt $allIssues.Count) {
            $ceilingReached = $true
            break
        }
        $page++
    } while ($response.paging -and $allIssues.Count -lt [int]$response.paging.total -and @($response.issues).Count -gt 0)

    $qualityGate = $null
    try {
        $qgQuery = ConvertTo-EncodedQuery @{ projectKey = $ProjectKey }
        $qualityGate = Invoke-SonarGet -Uri "$normalizedServer/api/qualitygates/project_status?$qgQuery" -Headers $headers
    }
    catch {
        Write-Warning "Quality-gate status could not be retrieved: $($_.Exception.Message)"
    }

    $metricKeys = 'bugs,vulnerabilities,code_smells,coverage,duplicated_lines_density,ncloc,reliability_rating,security_rating,sqale_rating'
    $measures = $null
    try {
        $measureQuery = ConvertTo-EncodedQuery @{ component = $ProjectKey; metricKeys = $metricKeys }
        $measures = Invoke-SonarGet -Uri "$normalizedServer/api/measures/component?$measureQuery" -Headers $headers
    }
    catch {
        Write-Warning "Project measures could not be retrieved: $($_.Exception.Message)"
    }

    $timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $projectOutput = Join-Path $OutputRoot $ProjectKey
    $outputDirectory = Join-Path $projectOutput $timestamp
    New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

    $raw = [ordered]@{
        serverUrl = $normalizedServer
        serverVersion = [string]$version
        projectKey = $ProjectKey
        exportedAt = (Get-Date).ToString('o')
        pagingTotal = $total
        exportedIssueCount = $allIssues.Count
        complete = (-not $ceilingReached -and ($null -eq $total -or $allIssues.Count -ge $total))
        issues = @($allIssues)
        qualityGate = $qualityGate
        measures = $measures
    }
    $raw | ConvertTo-Json -Depth 100 | Set-Content -LiteralPath (Join-Path $outputDirectory 'sonarqube-export.json') -Encoding UTF8

    $csvRows = foreach ($issue in $allIssues) {
        [pscustomobject]@{
            Key = $issue.key
            Type = $issue.type
            LegacySeverity = $issue.severity
            Impacts = Get-IssueImpactText -Issue $issue
            Status = $issue.status
            Resolution = $issue.resolution
            Rule = $issue.rule
            Component = $issue.component
            Line = $issue.line
            Message = $issue.message
            Effort = $issue.effort
            Debt = $issue.debt
            CreationDate = $issue.creationDate
            UpdateDate = $issue.updateDate
        }
    }
    $csvPath = Join-Path $outputDirectory 'issues.csv'
    @($csvRows) | Export-Csv -LiteralPath $csvPath -NoTypeInformation -Encoding UTF8

    $gateStatus = 'Not retrieved'
    if ($qualityGate -and $qualityGate.projectStatus) { $gateStatus = [string]$qualityGate.projectStatus.status }

    $countsByType = $allIssues | Group-Object type | Sort-Object Name
    $countsByLegacySeverity = $allIssues | Group-Object severity | Sort-Object Name
    $measureLines = @()
    if ($measures -and $measures.component -and $measures.component.measures) {
        foreach ($measure in $measures.component.measures) {
            $measureLines += ('| {0} | {1} |' -f (ConvertTo-MarkdownCell $measure.metric), (ConvertTo-MarkdownCell $measure.value))
        }
    }

    $markdown = New-Object System.Collections.Generic.List[string]
    [void]$markdown.Add("# SonarQube findings export — $ProjectKey")
    [void]$markdown.Add('')
    [void]$markdown.Add("- Server: $normalizedServer")
    [void]$markdown.Add("- Version: $version")
    [void]$markdown.Add("- Exported: $((Get-Date).ToString('yyyy-MM-dd HH:mm:ss zzz'))")
    [void]$markdown.Add("- Issues exported: $($allIssues.Count) / $total")
    [void]$markdown.Add("- Export complete: $(-not $ceilingReached -and ($null -eq $total -or $allIssues.Count -ge $total))")
    [void]$markdown.Add("- Quality gate: $gateStatus")
    [void]$markdown.Add('')
    [void]$markdown.Add('## Counts by issue type')
    [void]$markdown.Add('')
    [void]$markdown.Add('| Type | Count |')
    [void]$markdown.Add('|---|---:|')
    foreach ($group in $countsByType) { [void]$markdown.Add("| $(ConvertTo-MarkdownCell $group.Name) | $($group.Count) |") }
    [void]$markdown.Add('')
    [void]$markdown.Add('## Counts by legacy severity')
    [void]$markdown.Add('')
    [void]$markdown.Add('| Legacy severity | Count |')
    [void]$markdown.Add('|---|---:|')
    foreach ($group in $countsByLegacySeverity) { [void]$markdown.Add("| $(ConvertTo-MarkdownCell $group.Name) | $($group.Count) |") }
    [void]$markdown.Add('')
    [void]$markdown.Add('## Project measures')
    [void]$markdown.Add('')
    [void]$markdown.Add('| Metric | Value |')
    [void]$markdown.Add('|---|---:|')
    if ($measureLines.Count -gt 0) { foreach ($line in $measureLines) { [void]$markdown.Add($line) } }
    else { [void]$markdown.Add('| Not available | |') }
    [void]$markdown.Add('')
    [void]$markdown.Add('## Issue inventory')
    [void]$markdown.Add('')
    [void]$markdown.Add('| Key | Type | Impact / severity | Status | Rule | File | Line | Message |')
    [void]$markdown.Add('|---|---|---|---|---|---:|---|---|')
    foreach ($issue in $allIssues) {
        $row = '| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} |' -f `
            (ConvertTo-MarkdownCell $issue.key),
            (ConvertTo-MarkdownCell $issue.type),
            (ConvertTo-MarkdownCell (Get-IssueImpactText -Issue $issue)),
            (ConvertTo-MarkdownCell $issue.status),
            (ConvertTo-MarkdownCell $issue.rule),
            (ConvertTo-MarkdownCell $issue.component),
            (ConvertTo-MarkdownCell $issue.line),
            (ConvertTo-MarkdownCell $issue.message)
        [void]$markdown.Add($row)
    }
    [void]$markdown.Add('')
    [void]$markdown.Add('## Notes')
    [void]$markdown.Add('')
    [void]$markdown.Add('- This export is read-only; no SonarQube issue states or settings were changed.')
    [void]$markdown.Add('- Review `impacts[]` for MQR quality/severity. The legacy severity column alone may not represent MQR impact.')
    [void]$markdown.Add('- Findings are evidence for code review, not proof of a defect or vulnerability.')
    if ($ceilingReached) { [void]$markdown.Add('- **INCOMPLETE EXPORT:** the issue search reached the 10,000-result ceiling. Narrow/slice the query using supported filters and the live Web API documentation.') }
    $markdownPath = Join-Path $outputDirectory 'findings-report.md'
    $markdown | Set-Content -LiteralPath $markdownPath -Encoding UTF8

    Write-Host ''
    Write-Host 'Export completed.'
    Write-Host "Markdown: $markdownPath"
    Write-Host "CSV:      $csvPath"
    Write-Host "JSON:     $(Join-Path $outputDirectory 'sonarqube-export.json')"
    Write-Host "Complete: $(-not $ceilingReached -and ($null -eq $total -or $allIssues.Count -ge $total))"
    if ($ceilingReached) { Write-Warning 'The export is incomplete because the 10,000-result ceiling was reached.' }
}
finally {
    if ($tokenBstr -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($tokenBstr)
    }
    if ($secureToken) { $secureToken.Dispose() }
    $plainToken = $null
    $encryptedToken = $null
    $headers = $null
}
