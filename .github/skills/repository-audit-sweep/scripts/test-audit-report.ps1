#requires -Version 5.1
<#
.SYNOPSIS
    Checks that a completed audit report contains the required sections and no template placeholders.
.DESCRIPTION
    This is a structure/placeholder check only. It does not verify that the report's claims are true;
    the agent must compare every PASS statement to saved logs, screenshots, commands, and exit codes.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Path)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$reportPath = (Resolve-Path -LiteralPath $Path).Path
$content = [IO.File]::ReadAllText($reportPath)
$errors = New-Object 'System.Collections.Generic.List[string]'

$requiredHeadings = @(
    '^# Repository audit',
    '^## The short version$',
    '^## What was checked$',
    '^## What changed$',
    '^## What was found but not changed$',
    '^## What was found but not tested$',
    '^## What was tested — and what was not$',
    '^## Windows settings used during testing$',
    '^## Before and after$',
    '^## Appendix — files touched, and where the evidence is$',
    '^## What you need to do$'
)
foreach ($pattern in $requiredHeadings) {
    if ($content -notmatch "(?m)$pattern") { $errors.Add("Missing required heading: $pattern") }
}

$headingMatches = [regex]::Matches($content, '(?m)^#{1,6}\s+.+$')
if ($headingMatches.Count -gt 0 -and $headingMatches[$headingMatches.Count - 1].Value -ne '## What you need to do') {
    $errors.Add('The final report section must be "## What you need to do" so next actions remain last.')
}

$placeholderMatches = [regex]::Matches($content, '<[^>\r\n]+>')
foreach ($match in $placeholderMatches) {
    $errors.Add("Unresolved template placeholder: $($match.Value)")
}
if ($content -match '(?m)^\s*(TODO|TBD|FILL THIS IN)\b') {
    $errors.Add('Report contains TODO/TBD/FILL THIS IN text.')
}

$actionSection = [regex]::Match($content, '(?ms)^## What you need to do\s*\r?\n(.*)$')
if ($actionSection.Success) {
    $actionText = $actionSection.Groups[1].Value.Trim()
    if ([string]::IsNullOrWhiteSpace($actionText)) {
        $errors.Add('The final "What you need to do" section is empty.')
    }
    elseif ($actionText -notmatch '(?m)^\s*(\d+\.|[-*]\s|\*\*Nothing needed from you\.\*\*)') {
        $errors.Add('The final action section must contain numbered actions or **Nothing needed from you.**')
    }
}

if ($errors.Count -gt 0) {
    [Console]::Error.WriteLine("FAIL: Report validation found {0} issue(s):", $errors.Count)
    foreach ($item in $errors) { [Console]::Error.WriteLine(' - ' + $item) }
    exit 1
}

Write-Output "PASS: Report structure and placeholder checks passed: $reportPath"
Write-Output 'Reminder: This check cannot validate evidence or prove report claims.'
exit 0
