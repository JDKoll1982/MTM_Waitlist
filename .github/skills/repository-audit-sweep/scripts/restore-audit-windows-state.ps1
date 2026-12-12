#requires -Version 5.1
<#
.SYNOPSIS
    Restores the original Windows-state snapshot and independently verifies it.
.DESCRIPTION
    Runs the state script's restore action, then runs verify even when restore reports
    failure. It records both outputs and exit codes. This wrapper does not suppress a
    failed restore and does not claim success unless both child commands exit 0.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$StatePath,
    [string]$StateScriptPath = (Join-Path $PSScriptRoot 'windows-display-state.ps1'),
    [string]$EvidenceDirectory,
    [string]$PowerShellPath,
    [switch]$AllowDifferentIdentity
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$stateFile = (Resolve-Path -LiteralPath $StatePath).Path
$stateScript = (Resolve-Path -LiteralPath $StateScriptPath).Path
if (-not (Test-Path -LiteralPath $stateFile -PathType Leaf)) { throw "State snapshot not found: $StatePath" }
if (-not (Test-Path -LiteralPath $stateScript -PathType Leaf)) { throw "State script not found: $StateScriptPath" }

if ([string]::IsNullOrWhiteSpace($EvidenceDirectory)) {
    $EvidenceDirectory = Join-Path (Split-Path -Parent $stateFile) 'restore-evidence'
}
$null = New-Item -ItemType Directory -Path $EvidenceDirectory -Force
$evidence = (Resolve-Path -LiteralPath $EvidenceDirectory).Path

if ([string]::IsNullOrWhiteSpace($PowerShellPath)) {
    $preferredName = if ($PSVersionTable.PSEdition -eq 'Core') { 'pwsh.exe' } else { 'powershell.exe' }
    $resolved = Get-Command $preferredName -ErrorAction SilentlyContinue
    if ($null -eq $resolved) {
        $fallbackName = if ($preferredName -eq 'pwsh.exe') { 'powershell.exe' } else { 'pwsh.exe' }
        $resolved = Get-Command $fallbackName -ErrorAction SilentlyContinue
    }
    if ($null -eq $resolved) { throw 'Could not locate pwsh.exe or powershell.exe.' }
    $PowerShellPath = $resolved.Source
}
if (-not (Test-Path -LiteralPath $PowerShellPath -PathType Leaf)) {
    $command = Get-Command $PowerShellPath -ErrorAction SilentlyContinue
    if ($null -eq $command) { throw "PowerShell executable not found: $PowerShellPath" }
    $PowerShellPath = $command.Source
}

$started = Get-Date
$restoreArguments = @('-NoLogo', '-NoProfile', '-NonInteractive', '-File', $stateScript, '-Action', 'restore', '-Path', $stateFile, '-Confirm:$false')
if ($AllowDifferentIdentity) { $restoreArguments += '-AllowDifferentIdentity' }

$restoreOutput = @(& $PowerShellPath @restoreArguments 2>&1)
$restoreExitCode = [int]$LASTEXITCODE
$restoreText = ($restoreOutput | ForEach-Object { [string]$_ }) -join [Environment]::NewLine
$utf8 = [System.Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText((Join-Path $evidence 'restore-output.txt'), $restoreText + [Environment]::NewLine, $utf8)

# Always run verify. It provides an independent current-state reading even if restore failed.
$verifyArguments = @('-NoLogo', '-NoProfile', '-NonInteractive', '-File', $stateScript, '-Action', 'verify', '-Path', $stateFile)
$verifyOutput = @(& $PowerShellPath @verifyArguments 2>&1)
$verifyExitCode = [int]$LASTEXITCODE
$verifyText = ($verifyOutput | ForEach-Object { [string]$_ }) -join [Environment]::NewLine
[IO.File]::WriteAllText((Join-Path $evidence 'verify-output.txt'), $verifyText + [Environment]::NewLine, $utf8)

$success = ($restoreExitCode -eq 0 -and $verifyExitCode -eq 0)
$verdict = if ($success) { 'PASS: restore action and independent verify both exited 0.' } else { 'FAIL: machine state is not proven restored; inspect restore-output.txt and verify-output.txt.' }
$result = [pscustomobject]@{
    StartedAt = $started.ToString('o')
    CompletedAt = (Get-Date).ToString('o')
    Computer = $env:COMPUTERNAME
    User = [Environment]::UserName
    StatePath = $stateFile
    StateScriptPath = $stateScript
    RestoreExitCode = $restoreExitCode
    RestoreOutput = $restoreText
    VerifyExitCode = $verifyExitCode
    VerifyOutput = $verifyText
    Passed = $success
    Verdict = $verdict
}
[IO.File]::WriteAllText((Join-Path $evidence 'restore-verification.json'), (ConvertTo-Json -InputObject $result -Depth 8), $utf8)

if ($success) {
    Write-Output $result.Verdict
    Write-Output "Evidence: $evidence"
    exit 0
}

[Console]::Error.WriteLine($result.Verdict)
[Console]::Error.WriteLine("Restore exit code: $restoreExitCode; verify exit code: $verifyExitCode")
[Console]::Error.WriteLine("Evidence: $evidence")
if ($restoreExitCode -eq 2 -or $verifyExitCode -eq 2) { exit 2 }
exit 1
