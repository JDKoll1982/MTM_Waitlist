#requires -Version 5.1
<#
.SYNOPSIS
    Builds the end-of-run scoped source inventory and compares its paths with the baseline.
.DESCRIPTION
    Uses the same extensions and excluded directories as new-audit-run.ps1. Reports total
    files, counts by extension, and added/removed paths. It does not identify edits to
    existing files; use Git diff for that.
#>
[CmdletBinding()]
param(
    [string]$RepositoryPath = (Get-Location).Path,
    [Parameter(Mandatory)][string]$BaselineInventoryPath,
    [Parameter(Mandatory)][string]$OutputDirectory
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
            }
            elseif ($allowedExtensions -contains $item.Extension.ToLowerInvariant()) {
                $item
            }
        }
    }
}

$repo = [IO.Path]::GetFullPath((Resolve-Path -LiteralPath $RepositoryPath).Path)
$repoRoot = [IO.Path]::GetPathRoot($repo)
if ($repo.Length -gt $repoRoot.Length) { $repo = $repo.TrimEnd([char[]]@('\', '/')) }
$baselinePath = (Resolve-Path -LiteralPath $BaselineInventoryPath).Path
$baseline = ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($baselinePath)) -ErrorAction Stop
if ($baseline.PSObject.Properties.Name -notcontains 'RelativePaths' -or $baseline.PSObject.Properties.Name -notcontains 'TotalFiles') {
    throw 'Baseline inventory is missing RelativePaths or TotalFiles.'
}

$outCandidate = [IO.Path]::GetFullPath($OutputDirectory)
$repoPrefix = if ($repo.EndsWith([IO.Path]::DirectorySeparatorChar)) { $repo } else { $repo + [IO.Path]::DirectorySeparatorChar }
if ($outCandidate.Equals($repo, [StringComparison]::OrdinalIgnoreCase) -or $outCandidate.StartsWith($repoPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'OutputDirectory must be outside the repository so generated evidence is not included in the inventory.'
}
$null = New-Item -ItemType Directory -Path $outCandidate -Force
$out = (Resolve-Path -LiteralPath $outCandidate).Path
$files = @(Get-ScopedRepositoryFiles -Root $repo)
$relativePaths = @($files | ForEach-Object { $_.FullName.Substring($repo.Length).TrimStart([char[]]@('\', '/')) } | Sort-Object)
$extensionCounts = @(
    $files | Group-Object { $_.Extension.ToLowerInvariant() } | Sort-Object Name | ForEach-Object {
        [pscustomobject]@{ Extension = $_.Name; Count = $_.Count }
    }
)
$after = [pscustomobject]@{
    CapturedAt = (Get-Date).ToString('o')
    Scope = $baseline.Scope
    ExcludedDirectories = $baseline.ExcludedDirectories
    TotalFiles = $relativePaths.Count
    ByExtension = $extensionCounts
    RelativePaths = $relativePaths
}

$beforeSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
foreach ($path in @($baseline.RelativePaths)) { [void]$beforeSet.Add([string]$path) }
$afterSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
foreach ($path in $relativePaths) { [void]$afterSet.Add([string]$path) }
$added = @($relativePaths | Where-Object { -not $beforeSet.Contains([string]$_) })
$removed = @(@($baseline.RelativePaths) | Where-Object { -not $afterSet.Contains([string]$_) })

$comparison = [pscustomobject]@{
    ComparedAt = (Get-Date).ToString('o')
    BaselineTotalFiles = [int]$baseline.TotalFiles
    FinalTotalFiles = [int]$after.TotalFiles
    AddedFileCount = $added.Count
    RemovedFileCount = $removed.Count
    AddedFiles = $added
    RemovedFiles = $removed
    Note = 'Path inventory only. Existing-file edits are not counted; inspect git diff and the scanner reports.'
}
$utf8 = [System.Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText((Join-Path $out 'repository-inventory-final.json'), (ConvertTo-Json -InputObject $after -Depth 8), $utf8)
[IO.File]::WriteAllText((Join-Path $out 'inventory-comparison.json'), (ConvertTo-Json -InputObject $comparison -Depth 8), $utf8)

Write-Output "Baseline files: $($comparison.BaselineTotalFiles)"
Write-Output "Final files:    $($comparison.FinalTotalFiles)"
Write-Output "Added paths:    $($comparison.AddedFileCount)"
Write-Output "Removed paths:  $($comparison.RemovedFileCount)"
Write-Output "Results:        $out"
