<#
.SYNOPSIS
Export allowlisted, sanitized configuration templates.

.DESCRIPTION
Copies supported VS Code, Copilot, Serena, Git, and Windows Terminal configuration after redacting likely secrets and replacing source-profile paths with portable placeholders.

.EXAMPLE
Get-Help .\Export-PortableConfiguration.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Medium')]
param(
    [string]$OutputDirectory = (Join-Path (Get-Location) 'Sonicqube_Setup/Configuration'),
    [switch]$IncludePowerShellProfile
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Protect-String {
    param([AllowNull()][string]$Value)
    if ($null -eq $Value) { return $Value }
    $result = $Value
    $result = [regex]::Replace($result, '(?i)(https?://)[^/@\s:]+:[^/@\s]+@', '$1<REDACTED>@')
    $result = [regex]::Replace($result, '(?i)([?&](?:access_token|refresh_token|token|api_key|apikey|client_secret|password|secret)=)[^&\s]+', '$1<REDACTED>')
    $result = [regex]::Replace($result, '(?i)\b(?:gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|xox[baprs]-[A-Za-z0-9-]{10,}|sq[bap]_[A-Za-z0-9_-]{10,})\b', '<REDACTED_TOKEN>')
    $result = [regex]::Replace($result, '(?i)(Bearer\s+)[A-Za-z0-9._~+/=-]{12,}', '$1<REDACTED>')
    # Longest profile paths first, otherwise USERPROFILE consumes the APPDATA/LOCALAPPDATA prefixes.
    if ($env:LOCALAPPDATA) { $result = [regex]::Replace($result, [regex]::Escape($env:LOCALAPPDATA), '__LOCALAPPDATA__', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase) }
    if ($env:APPDATA) { $result = [regex]::Replace($result, [regex]::Escape($env:APPDATA), '__APPDATA__', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase) }
    if ($env:USERPROFILE) { $result = [regex]::Replace($result, [regex]::Escape($env:USERPROFILE), '__USERPROFILE__', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase) }
    return $result
}

function Protect-Object {
    param($Value, [string]$PropertyName = '')
    $sensitiveName = '(?i)(password|passwd|token|secret|api.?key|client.?secret|credential|authorization|private.?key|cookie|connection.?string|access.?key|extraheader)'
    if ($PropertyName -match $sensitiveName) {
        if ($Value -is [string] -and ($Value -match '^\$env:' -or $Value -match '^\$\{input:' -or $Value -match '^<.*>$')) { return $Value }
        return '<REDACTED>'
    }
    if ($null -eq $Value) { return $null }
    if ($Value -is [System.Collections.IDictionary]) {
        $clean = [ordered]@{}
        foreach ($key in $Value.Keys) { $clean[$key] = Protect-Object -Value $Value[$key] -PropertyName ([string]$key) }
        return $clean
    }
    if ($Value -is [System.Collections.IEnumerable] -and $Value -isnot [string]) {
        $items = @()
        foreach ($item in $Value) { $items += ,(Protect-Object -Value $item) }
        return ,$items
    }
    if ($Value -is [string]) { return (Protect-String -Value $Value) }
    return $Value
}

function Get-SanitizedContent {
    param([System.IO.FileInfo]$File)
    $raw = Get-Content -LiteralPath $File.FullName -Raw -ErrorAction Stop
    if ($File.Extension -ieq '.json') {
        try {
            $parsed = ConvertFrom-Json -InputObject $raw -AsHashtable -Depth 100 -ErrorAction Stop
            $clean = Protect-Object -Value $parsed
            return ($clean | ConvertTo-Json -Depth 100)
        } catch {
            throw "JSON parse failed for '$($File.FullName)'; refusing to export unsanitized content. $($_.Exception.Message)"
        }
    }
    $lines = foreach ($line in ($raw -split "`r?`n")) {
        if ($line -match '^\s*([^#:=]+?)\s*[:=]\s*(.*)$' -and $Matches[1] -match '(?i)(password|passwd|token|secret|api.?key|client.?secret|credential|authorization|private.?key|cookie|connection.?string|access.?key|extraheader)') {
            $keyName = $Matches[1]; $secretValue = $Matches[2]
            if ($secretValue -match '^\$env:' -or $secretValue -match '^\$\{input:' -or $secretValue -match '^<.*>$') { "$keyName`: $secretValue" }
            else { "$keyName`: <REDACTED>" }
        } else {
            Protect-String -Value $line
        }
    }
    return ($lines -join [Environment]::NewLine)
}

$root = $OutputDirectory
$mapping = [System.Collections.Generic.List[object]]::new()
$candidates = @(
    @{ Source=(Join-Path $env:APPDATA 'Code/User/settings.json'); Relative='VSCode/settings.json.template'; Destination='%APPDATA%\Code\User\settings.json'; Category='VSCode' },
    @{ Source=(Join-Path $env:APPDATA 'Code/User/keybindings.json'); Relative='VSCode/keybindings.json.template'; Destination='%APPDATA%\Code\User\keybindings.json'; Category='VSCode' },
    @{ Source=(Join-Path $env:APPDATA 'Code/User/mcp.json'); Relative='VSCode/mcp.json.template'; Destination='%APPDATA%\Code\User\mcp.json'; Category='VSCode' },
    @{ Source=(Join-Path $HOME '.copilot/settings.json'); Relative='Copilot/settings.json.template'; Destination='%USERPROFILE%\.copilot\settings.json'; Category='Copilot' },
    @{ Source=(Join-Path $HOME '.copilot/config.json'); Relative='Copilot/config.json.template'; Destination='%USERPROFILE%\.copilot\config.json'; Category='Copilot' },
    @{ Source=(Join-Path $HOME '.copilot/mcp-config.json'); Relative='Copilot/mcp-config.json.template'; Destination='%USERPROFILE%\.copilot\mcp-config.json'; Category='Copilot' },
    @{ Source=(Join-Path $HOME '.serena/serena_config.yml'); Relative='Serena/serena_config.yml.template'; Destination='%USERPROFILE%\.serena\serena_config.yml'; Category='Serena' },
    @{ Source=(Join-Path $HOME '.gitconfig'); Relative='Git/.gitconfig.template'; Destination='%USERPROFILE%\.gitconfig'; Category='Git' }
)

$terminalCandidates = @(
    (Join-Path $env:LOCALAPPDATA 'Packages/Microsoft.WindowsTerminal_8wekyb3d8bbwe/LocalState/settings.json'),
    (Join-Path $env:LOCALAPPDATA 'Microsoft/Windows Terminal/settings.json')
)
foreach ($terminalPath in $terminalCandidates) {
    if (Test-Path -LiteralPath $terminalPath) {
        $candidates += @{ Source=$terminalPath; Relative='WindowsTerminal/settings.json.template'; Destination='%LOCALAPPDATA%\Microsoft\Windows Terminal\settings.json'; Category='WindowsTerminal' }
        break
    }
}
if ($IncludePowerShellProfile -and (Test-Path -LiteralPath $PROFILE)) {
    $candidates += @{ Source=$PROFILE; Relative='PowerShell/Microsoft.PowerShell_profile.ps1.template'; Destination='<REVIEW-MANUALLY-DO-NOT-AUTO-APPLY>'; Category='PowerShell' }
}

foreach ($candidate in $candidates) {
    if (-not (Test-Path -LiteralPath $candidate.Source -PathType Leaf)) { continue }
    $sourceFile = Get-Item -LiteralPath $candidate.Source
    $target = Join-Path $root $candidate.Relative
    $action = 'ReviewAndMerge'
    $notes = if ($candidate.Category -eq 'PowerShell') { 'Manual review only; never auto-apply executable profile content.' } else { 'Review for destination-specific paths and merge with existing settings.' }
    try {
        $targetDir = Split-Path -Parent $target
        if (-not (Test-Path -LiteralPath $targetDir)) {
            if ($PSCmdlet.ShouldProcess($targetDir, 'Create configuration export directory')) { New-Item -ItemType Directory -Path $targetDir -Force | Out-Null }
        }
        $content = Get-SanitizedContent -File $sourceFile
        if ($PSCmdlet.ShouldProcess($target, "Write sanitized configuration template from $($sourceFile.Name)")) {
            Set-Content -LiteralPath $target -Value $content -Encoding utf8
        }
    } catch {
        # One unparsable file must not stop the rest of the export; record the exclusion instead.
        $action = 'ExcludeUnsanitized'
        $notes = "Not exported: $($_.Exception.Message) Re-create this file by hand on the destination."
    }
    $mapping.Add([pscustomobject]@{
        SourceRelativePath = $candidate.Relative
        DestinationPath = $candidate.Destination
        Approved = 'false'
        Action = $action
        Dependencies = ''
        Redactions = 'Sensitive property names/recognizable tokens/URL credentials redacted; source paths converted to placeholders'
        Notes = $notes
    })
}

$mapPath = Join-Path $root 'configuration-map.csv'
if ($PSCmdlet.ShouldProcess($mapPath, 'Write configuration migration map')) {
    $mapping | Export-Csv -LiteralPath $mapPath -NoTypeInformation -Encoding utf8
}

Write-Host "Sanitized configuration export complete: $root"
Write-Host "Files exported: $($mapping.Count). All map rows default to Approved=false."
Write-Warning 'Review every exported file; this automated redaction is a safety layer, not a guarantee. Exclude any file whose contents cannot be confidently sanitized.'
