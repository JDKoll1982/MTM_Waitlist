# csharp-xaml-graph: generated script; edits are replaced on the next update.
<#
.SYNOPSIS
    Prints the evidence a C#/XAML conventions profile is built from.

.DESCRIPTION
    Runs the headless CLI and reports the conventions and dependency counts per category, plus whether
    a profile already exists, so the profile questions in the conversation can be answered from real
    evidence instead of a guess. Nothing about a repository is hardcoded.

.PARAMETER RepoPath
    Repository to inspect. Defaults to the current directory.

.PARAMETER CliPath
    Path to out/query.js. Defaults to $env:CSHARP_XAML_GRAPH_CLI, then a local out/query.js, then the
    newest installed extension folder that ships one.

.EXAMPLE
    pwsh -File Get-ProfileEvidence.ps1 -RepoPath .
#>
[CmdletBinding()]
param(
    [Parameter()][string]$RepoPath = (Get-Location).Path,
    [Parameter()][string]$CliPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Resolve-Cli {
    param([string]$Explicit)

    if ($Explicit) {
        if (-not (Test-Path -LiteralPath $Explicit)) { throw "CLI not found: $Explicit" }
        return (Resolve-Path -LiteralPath $Explicit).Path
    }
    if ($env:CSHARP_XAML_GRAPH_CLI -and (Test-Path -LiteralPath $env:CSHARP_XAML_GRAPH_CLI)) {
        return (Resolve-Path -LiteralPath $env:CSHARP_XAML_GRAPH_CLI).Path
    }
    $local = Join-Path (Get-Location) 'out/query.js'
    if (Test-Path -LiteralPath $local) { return (Resolve-Path -LiteralPath $local).Path }

    $roots = @(
        $env:VSCODE_EXTENSIONS,
        (Join-Path $HOME '.vscode/extensions'),
        (Join-Path $HOME '.vscode-insiders/extensions'),
        (Join-Path $HOME '.vscode-server/extensions')
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) }

    foreach ($root in $roots) {
        foreach ($folder in (Get-ChildItem -LiteralPath $root -Directory -Filter '*csharp-xaml-graph*' -ErrorAction SilentlyContinue | Sort-Object Name -Descending)) {
            $candidate = Join-Path $folder.FullName 'out/query.js'
            if (Test-Path -LiteralPath $candidate) { return $candidate }
        }
    }

    throw 'out/query.js not found. Build it with npm run compile in the extension checkout, pass -CliPath, or set CSHARP_XAML_GRAPH_CLI.'
}

if (-not (Test-Path -LiteralPath $RepoPath)) { throw "Repository not found: $RepoPath" }
if (-not (Get-Command node -ErrorAction SilentlyContinue)) { throw 'node is not on PATH.' }

$repository = (Resolve-Path -LiteralPath $RepoPath).Path
$cli = Resolve-Cli -Explicit $CliPath
$profilePath = Join-Path $repository 'csharp-xaml-graph.profile.json'

'profile:    {0}' -f $(if (Test-Path -LiteralPath $profilePath) { $profilePath } else { '(none yet)' })

$raw = & node $cli $repository --conventions
if ($LASTEXITCODE -ne 0) { throw "The CLI exited with code $LASTEXITCODE." }

# The CLI answers with one object: totalMatches, truncated, and the violations it kept.
$payload = $raw | ConvertFrom-Json
$violations = @()
if ($null -ne $payload.PSObject.Properties['violations']) { $violations = @($payload.violations) }

if ($null -ne $payload.PSObject.Properties['totalMatches']) {
    'conventions: {0} violation(s) found, {1} listed' -f $payload.totalMatches, $violations.Count
}
else {
    'conventions: {0} violation(s)' -f $violations.Count
}
if ($null -ne $payload.PSObject.Properties['truncated'] -and $payload.truncated) {
    'note: the list was truncated; raise --limit to see every violation.'
}

$violations |
    Group-Object category |
    Sort-Object Count -Descending |
    ForEach-Object { '  {0,-24} {1}' -f $_.Name, $_.Count }

''
'Answer the profile questions from the evidence quoted in the conversation. Never invent a type, call, attribute or root element it does not show.'
