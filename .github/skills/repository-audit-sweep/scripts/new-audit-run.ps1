#requires -Version 5.1
<#
.SYNOPSIS
    Creates an external audit-run folder and records the repository's starting state.
.DESCRIPTION
    Captures the starting Git commit, branch, dirty-file list, and scoped source inventory.
    It does not edit repository files, run builds, change Windows settings, or capture secrets.
#>
[CmdletBinding()]
param(
    [string]$RepositoryPath = (Get-Location).Path,
    [string]$OutputRoot = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'RepositoryAuditSweep\Runs'),
    [string]$RunId,
    [switch]$SkipInventory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-ScopedRepositoryFiles {
    param([Parameter(Mandatory)][string]$Root)

    $excludedDirectoryNames = @('.git', 'bin', 'obj', 'artifacts', 'node_modules', '.vs', '.idea')
    $allowedExtensions = @('.cs', '.xaml', '.resw', '.ps1', '.cmd', '.sql', '.md')
    $pending = [System.Collections.Generic.Stack[string]]::new()
    $pending.Push($Root)

    while ($pending.Count -gt 0) {
        $directory = $pending.Pop()
        foreach ($item in @(Get-ChildItem -LiteralPath $directory -Force -ErrorAction Stop)) {
            if ($item.PSIsContainer) {
                if ($excludedDirectoryNames -contains $item.Name) { continue }
                if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { continue }
                $pending.Push($item.FullName)
                continue
            }
            if ($allowedExtensions -contains $item.Extension.ToLowerInvariant()) {
                $item
            }
        }
    }
}

function Invoke-GitCapture {
    param([Parameter(Mandatory)][string]$Root, [Parameter(Mandatory)][string[]]$GitArguments)
    $gitCommand = Get-Command git.exe -ErrorAction SilentlyContinue
    if ($null -eq $gitCommand) { $gitCommand = Get-Command git -ErrorAction SilentlyContinue }
    if ($null -eq $gitCommand) {
        return [pscustomobject]@{ Available = $false; ExitCode = 127; Text = 'Git executable not found.' }
    }

    $output = @(& $gitCommand.Source -C $Root @GitArguments 2>&1)
    $code = $LASTEXITCODE
    return [pscustomobject]@{
        Available = $true
        ExitCode = [int]$code
        Text = (($output | ForEach-Object { [string]$_ }) -join [Environment]::NewLine).TrimEnd()
    }
}

function Normalize-DirectoryPath {
    param([Parameter(Mandatory)][string]$Path)
    $full = [IO.Path]::GetFullPath($Path)
    $rootPath = [IO.Path]::GetPathRoot($full)
    if ($full.Length -gt $rootPath.Length) {
        return $full.TrimEnd([char[]]@('\', '/'))
    }
    return $full
}

$repo = Normalize-DirectoryPath -Path (Resolve-Path -LiteralPath $RepositoryPath).Path
if (-not (Test-Path -LiteralPath $repo -PathType Container)) {
    throw "RepositoryPath is not a directory: $RepositoryPath"
}

$outputFull = Normalize-DirectoryPath -Path $OutputRoot
$repoPrefix = if ($repo.EndsWith([IO.Path]::DirectorySeparatorChar)) { $repo } else { $repo + [IO.Path]::DirectorySeparatorChar }
if ($outputFull.Equals($repo, [StringComparison]::OrdinalIgnoreCase) -or
    $outputFull.StartsWith($repoPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw "OutputRoot must be outside the repository. Repository: '$repo'; output: '$outputFull'."
}

if ([string]::IsNullOrWhiteSpace($RunId)) {
    $RunId = Get-Date -Format 'yyyy-MM-dd-HHmmss'
}
if ($RunId -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,79}$') {
    throw 'RunId may contain only letters, numbers, dot, underscore, and hyphen; it must start with a letter or number.'
}

$runDirectory = Join-Path $outputFull $RunId
if (Test-Path -LiteralPath $runDirectory) {
    throw "Run folder already exists; refusing to overwrite it: $runDirectory"
}

$null = New-Item -ItemType Directory -Path $runDirectory -Force
foreach ($child in @('baseline', 'logs', 'screenshots', 'display-checkpoints', 'automation')) {
    $null = New-Item -ItemType Directory -Path (Join-Path $runDirectory $child) -Force
}

$commit = Invoke-GitCapture -Root $repo -GitArguments @('rev-parse', 'HEAD')
$branch = Invoke-GitCapture -Root $repo -GitArguments @('branch', '--show-current')
$status = Invoke-GitCapture -Root $repo -GitArguments @('status', '--porcelain=v1', '--untracked-files=all')
$diffStat = Invoke-GitCapture -Root $repo -GitArguments @('diff', '--stat')
$cachedDiffStat = Invoke-GitCapture -Root $repo -GitArguments @('diff', '--cached', '--stat')

$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText((Join-Path (Join-Path $runDirectory 'baseline') 'git-status.txt'), $status.Text + [Environment]::NewLine, $utf8NoBom)
[IO.File]::WriteAllText((Join-Path (Join-Path $runDirectory 'baseline') 'git-diff-stat.txt'), $diffStat.Text + [Environment]::NewLine, $utf8NoBom)
[IO.File]::WriteAllText((Join-Path (Join-Path $runDirectory 'baseline') 'git-diff-cached-stat.txt'), $cachedDiffStat.Text + [Environment]::NewLine, $utf8NoBom)

$inventory = @()
if (-not $SkipInventory) {
    $files = @(Get-ScopedRepositoryFiles -Root $repo)
    $byExtension = @(
        $files | Group-Object { $_.Extension.ToLowerInvariant() } | Sort-Object Name | ForEach-Object {
            [pscustomobject]@{ Extension = $_.Name; Count = $_.Count }
        }
    )
    $inventory = [pscustomobject]@{
        CapturedAt = (Get-Date).ToString('o')
        Scope = @('.cs', '.xaml', '.resw', '.ps1', '.cmd', '.sql', '.md')
        ExcludedDirectories = @('.git', 'bin', 'obj', 'artifacts', 'node_modules', '.vs', '.idea')
        TotalFiles = $files.Count
        ByExtension = $byExtension
        RelativePaths = @($files | ForEach-Object { $_.FullName.Substring($repo.Length).TrimStart([char[]]@('\', '/')) } | Sort-Object)
    }
    $inventoryJson = ConvertTo-Json -InputObject $inventory -Depth 8
    [IO.File]::WriteAllText((Join-Path (Join-Path $runDirectory 'baseline') 'repository-inventory.json'), $inventoryJson, $utf8NoBom)
}

$commitValue = if ($commit.ExitCode -eq 0) { $commit.Text } else { $null }
$branchValue = if ($branch.ExitCode -eq 0) { $branch.Text } else { $null }
$inventorySummary = $null
if (-not $SkipInventory) {
    $inventorySummary = [pscustomobject]@{ TotalFiles = $inventory.TotalFiles; ByExtension = $inventory.ByExtension }
}
$gitSummary = [pscustomobject]@{
    Available = $commit.Available
    Commit = $commitValue
    Branch = $branchValue
    StatusExitCode = $status.ExitCode
    DirtyFileListCaptured = ($status.ExitCode -eq 0)
    DiffStatExitCode = $diffStat.ExitCode
    CachedDiffStatExitCode = $cachedDiffStat.ExitCode
}
$manifest = [pscustomobject]@{
    SchemaVersion = 1
    RunId = $RunId
    StartedAt = (Get-Date).ToString('o')
    StartedAtUtc = [DateTime]::UtcNow.ToString('o')
    Computer = $env:COMPUTERNAME
    User = [Environment]::UserName
    PowerShellVersion = $PSVersionTable.PSVersion.ToString()
    RepositoryPath = $repo
    OutputPath = $runDirectory
    Git = $gitSummary
    Inventory = $inventorySummary
    Notes = 'Initial repository metadata only. Build/test results and Windows state must be captured separately.'
}
$manifestJson = ConvertTo-Json -InputObject $manifest -Depth 10
[IO.File]::WriteAllText((Join-Path $runDirectory 'run-metadata.json'), $manifestJson, $utf8NoBom)

Write-Output "Created audit run: $runDirectory"
if ($commit.ExitCode -eq 0) { Write-Output "Starting commit: $($commit.Text)" } else { Write-Warning "Could not capture starting commit: $($commit.Text)" }
if ($status.ExitCode -eq 0) {
    $dirtyCount = @($status.Text -split '\r?\n' | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }).Count
    Write-Output "Pre-existing Git status entries: $dirtyCount (full list: baseline\git-status.txt)"
} else {
    Write-Warning "Could not capture Git status: $($status.Text)"
}
if (-not $SkipInventory) { Write-Output "Scoped source files: $($inventory.TotalFiles)" }
Write-Output 'Next: save the Windows baseline with windows-display-state.ps1 -Action save.'
