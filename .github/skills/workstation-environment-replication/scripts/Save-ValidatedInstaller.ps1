<#
.SYNOPSIS
Download and inspect an official installer without executing it.

.DESCRIPTION
Downloads an HTTPS artifact only from an explicit host allowlist, validates each redirect host, checks file identity/size/hash/signature and records the result. Never launches the downloaded file.

.EXAMPLE
Get-Help .\Save-ValidatedInstaller.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Low')]
param(
    [Parameter(Mandatory)][uri]$Uri,
    [Parameter(Mandatory)][string[]]$AllowedHost,
    [Parameter(Mandatory)][string]$FileName,
    [Parameter(Mandatory)][string]$Product,
    [string]$PackageId = '',
    [string]$PackageManager = 'DirectDownload',
    [string]$InstalledVersion = '',
    [string]$ExpectedVersion = '',
    [string]$ExpectedPublisher = '',
    [string]$OfficialPage = '',
    [string]$OutputDirectory = (Join-Path (Get-Location) 'Sonicqube_Setup/Installers'),
    [long]$MinimumBytes = 1024,
    [long]$MaximumBytes = 5368709120,
    [string]$ExpectedSha256 = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Protect-UrlForReport {
    param([string]$Value)
    if ([string]::IsNullOrWhiteSpace($Value)) { return $Value }
    try {
        $builder = [System.UriBuilder]::new($Value)
        if ($builder.Query -match '(?i)(?:^|[&?])(?:access_token|refresh_token|token|api_key|apikey|client_secret|password|secret|sig|signature|auth|credential|x-amz-[^=]+|sv|se|sp|sr|st|skoid|sktid|skt|ske|sks|skv)=') {
            $builder.Query = '<REDACTED_QUERY>'
        }
        if ($builder.UserName -or $builder.Password) { $builder.UserName = ''; $builder.Password = '' }
        return $builder.Uri.AbsoluteUri
    } catch { return '<URL REDACTED: unable to safely normalize>' }
}

function Get-FileIdentity {
    param([Parameter(Mandatory)][string]$Path)
    $stream = [System.IO.File]::OpenRead($Path)
    try {
        $buffer = [byte[]]::new(8)
        $read = $stream.Read($buffer, 0, $buffer.Length)
    } finally { $stream.Dispose() }
    $hex = [BitConverter]::ToString($buffer, 0, $read).Replace('-', '')
    $type = if ($hex.StartsWith('4D5A')) { 'PE/Windows executable' }
        elseif ($hex.StartsWith('D0CF11E0')) { 'OLE compound document (possible MSI)' }
        elseif ($hex.StartsWith('504B0304') -or $hex.StartsWith('504B0506') -or $hex.StartsWith('504B0708')) { 'ZIP container (possible MSIX/ZIP)' }
        elseif ($hex.StartsWith('7F454C46')) { 'ELF binary' }
        else { 'Unknown/other' }
    $headStream = [System.IO.File]::OpenRead($Path)
    try {
        $headBuffer = [byte[]]::new([Math]::Min(4096, [int]$headStream.Length))
        $headRead = $headStream.Read($headBuffer, 0, $headBuffer.Length)
    } finally { $headStream.Dispose() }
    $headText = [Text.Encoding]::UTF8.GetString($headBuffer, 0, $headRead)
    $architecture = 'Not verified'
    if ($type -eq 'PE/Windows executable') {
        $peStream = [System.IO.File]::OpenRead($Path)
        $reader = $null
        try {
            $reader = [System.IO.BinaryReader]::new($peStream)
            $peStream.Position = 0x3C
            $peOffset = $reader.ReadInt32()
            if ($peOffset -ge 64 -and $peOffset -lt ($peStream.Length - 6)) {
                $peStream.Position = $peOffset
                $signature = $reader.ReadUInt32()
                $machine = $reader.ReadUInt16()
                if ($signature -eq 0x00004550) {
                    $architecture = switch ($machine) {
                        0x014C { 'x86' }
                        0x8664 { 'x64' }
                        0xAA64 { 'ARM64' }
                        0x01C4 { 'ARM' }
                        default { ('Unknown PE machine 0x{0:X4}' -f $machine) }
                    }
                }
            }
        } catch { $architecture = 'PE architecture read failed' }
        finally { if ($reader) { $reader.Dispose() } else { $peStream.Dispose() } }
    }
    return [pscustomobject]@{ Type=$type; Magic=$hex; IsHtml=($headText -match '(?is)^\s*(<!doctype\s+html|<html|<head|<body)'); Architecture=$architecture }
}

if ($Uri.Scheme -ne 'https') { throw 'Only HTTPS installer downloads are permitted.' }
if ([IO.Path]::GetFileName($FileName) -ne $FileName) { throw 'FileName must be a simple filename, not a path.' }
$allowed = @($AllowedHost | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ })
if ($Uri.DnsSafeHost.ToLowerInvariant() -notin $allowed) { throw "Initial host '$($Uri.DnsSafeHost)' is not in AllowedHost." }
if (-not (Test-Path -LiteralPath $OutputDirectory)) { New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null }
$target = Join-Path $OutputDirectory $FileName
if (Test-Path -LiteralPath $target) { throw "Target already exists; refusing to overwrite: $target. Choose a new filename." }

$downloadAt = (Get-Date).ToString('o')
$status = 'Failed'; $notes = [System.Collections.Generic.List[string]]::new()
$size = 0L; $hash = ''; $fileType = ''; $architecture = 'Not verified'; $signatureStatus = 'NotChecked'; $publisher = ''; $productVersion = ''; $finalHost = ''
$reportedUrl = Protect-UrlForReport -Value $Uri.AbsoluteUri
$discardFile = $false

try {
    if (-not $PSCmdlet.ShouldProcess($target, "Download $Product from approved HTTPS host")) { return }

    # Disable automatic redirects so every hop is checked against the reviewed host allowlist.
    $handler = [System.Net.Http.HttpClientHandler]::new()
    $handler.AllowAutoRedirect = $false
    $client = [System.Net.Http.HttpClient]::new($handler)
    $currentUri = $Uri
    $downloaded = $false
    try {
        for ($redirectCount = 0; $redirectCount -le 10; $redirectCount++) {
            if ($currentUri.Scheme -ne 'https') { throw "Redirect attempted a non-HTTPS URL: $($currentUri.Scheme)" }
            $currentHost = $currentUri.DnsSafeHost.ToLowerInvariant()
            if ($currentHost -notin $allowed) { throw "Redirect host '$currentHost' is not in AllowedHost. Add it only after official-source verification." }

            $request = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::Get, $currentUri)
            $response = $null
            try {
                $response = $client.SendAsync($request, [System.Net.Http.HttpCompletionOption]::ResponseHeadersRead).GetAwaiter().GetResult()
                $statusCode = [int]$response.StatusCode
                if ($statusCode -in @(301,302,303,307,308)) {
                    $location = $response.Headers.Location
                    if (-not $location) { throw "HTTP redirect $statusCode did not include a Location header." }
                    $nextUri = if ($location.IsAbsoluteUri) { $location } else { [uri]::new($currentUri, $location) }
                    $response.Dispose(); $request.Dispose()
                    $currentUri = $nextUri
                    continue
                }
                $response.EnsureSuccessStatusCode()
                $contentLength = $response.Content.Headers.ContentLength
                if ($null -ne $contentLength -and ($contentLength -lt $MinimumBytes -or $contentLength -gt $MaximumBytes)) {
                    throw "Content-Length $contentLength is outside allowed range $MinimumBytes..$MaximumBytes bytes."
                }
                $finalHost = $currentHost
                $inputStream = $response.Content.ReadAsStreamAsync().GetAwaiter().GetResult()
                $outputStream = [System.IO.File]::Open($target, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
                $buffer = [byte[]]::new(1048576)
                $totalBytes = 0L
                try {
                    while (($readCount = $inputStream.Read($buffer, 0, $buffer.Length)) -gt 0) {
                        $totalBytes += $readCount
                        if ($totalBytes -gt $MaximumBytes) {
                            $discardFile = $true
                            throw "Download exceeded configured maximum size of $MaximumBytes bytes."
                        }
                        $outputStream.Write($buffer, 0, $readCount)
                    }
                } finally { $outputStream.Dispose(); $inputStream.Dispose() }
                $downloaded = $true
                break
            } finally {
                if ($response) { $response.Dispose() }
                $request.Dispose()
            }
        }
    } finally { $client.Dispose(); $handler.Dispose() }

    if (-not $downloaded) { throw 'Maximum redirect count exceeded or no downloadable response was received.' }
    $file = Get-Item -LiteralPath $target
    $size = $file.Length
    if ($size -lt $MinimumBytes -or $size -gt $MaximumBytes) { throw "Downloaded size $size is outside allowed range $MinimumBytes..$MaximumBytes bytes." }
    $identity = Get-FileIdentity -Path $target
    $fileType = $identity.Type
    $architecture = $identity.Architecture
    if ($identity.IsHtml) { $discardFile = $true; throw 'Downloaded content is an HTML/login/error page, not an installer.' }
    $extension = $file.Extension.ToLowerInvariant()
    $expectedType = switch ($extension) {
        '.exe' { 'PE/Windows executable' }
        '.dll' { 'PE/Windows executable' }
        '.msi' { 'OLE compound document (possible MSI)' }
        { $_ -in @('.msix','.appx','.zip') } { 'ZIP container (possible MSIX/ZIP)' }
        default { '' }
    }
    if ($expectedType -and $fileType -ne $expectedType) {
        $discardFile = $true
        throw "File signature '$fileType' does not match expected type for '$extension' ('$expectedType')."
    }

    $hash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
    if ($ExpectedSha256 -and $hash -ne $ExpectedSha256.ToUpperInvariant()) { throw 'SHA-256 does not match ExpectedSha256.' }
    $signature = Get-AuthenticodeSignature -LiteralPath $target -ErrorAction SilentlyContinue
    if ($signature) {
        $signatureStatus = [string]$signature.Status
        if ($signature.SignerCertificate) { $publisher = $signature.SignerCertificate.Subject }
    }
    if ($extension -in @('.exe','.dll')) {
        $versionInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($target)
        $productVersion = $versionInfo.ProductVersion
        if (-not $productVersion) { $productVersion = $versionInfo.FileVersion }
    }
    if ($ExpectedPublisher -and $publisher -notlike "*$ExpectedPublisher*") {
        $status = 'Failed'
        $notes.Add("Publisher '$publisher' did not match expected publisher '$ExpectedPublisher'.")
    } elseif ($ExpectedVersion -and $productVersion -and $productVersion -notlike "*$ExpectedVersion*") {
        $status = 'Failed'
        $notes.Add("Embedded version '$productVersion' did not match expected '$ExpectedVersion'.")
    } elseif ($signatureStatus -eq 'Valid' -and $productVersion -and $finalHost -in $allowed -and $architecture -in @('x86','x64','ARM64','ARM')) {
        $status = 'Passed'
    } else {
        $status = 'Partial'
        if ($signatureStatus -ne 'Valid') { $notes.Add("Authenticode status: $signatureStatus") }
        if (-not $productVersion) { $notes.Add('Embedded product/file version unavailable; verify version using official release metadata.') }
        if ($architecture -notin @('x86','x64','ARM64','ARM')) { $notes.Add('Architecture was not verified from PE metadata; verify the official release artifact metadata.') }
        if ($finalHost -notin $allowed) { $notes.Add('Final download host not validated.') }
    }
} catch {
    $notes.Add($_.Exception.Message)
    if (Test-Path -LiteralPath $target) {
        if ($discardFile) { Remove-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue }
        elseif ((Get-Item -LiteralPath $target).Length -lt $MinimumBytes) { Remove-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue }
    }
}

$result = [pscustomobject]@{
    Product=$Product; PackageId=$PackageId; InstalledVersion=$InstalledVersion; DownloadedVersion=$productVersion
    Architecture=$architecture; PackageManager=$PackageManager; OfficialPage=$OfficialPage; SourceUrl=$reportedUrl
    FinalHost=$finalHost; LocalFile=if (Test-Path -LiteralPath $target) { [IO.Path]::GetFileName($target) } else { '' }
    FileSizeBytes=$size; SHA256=$hash; FileType=$fileType; SignatureStatus=$signatureStatus; Publisher=$publisher
    DownloadDate=$downloadAt; ValidationStatus=$status; Notes=($notes -join ' ')
}
$manifest = Join-Path (Split-Path -Parent $OutputDirectory) 'DOWNLOAD-MANIFEST.csv'
if (Test-Path -LiteralPath $manifest) { $result | Export-Csv -LiteralPath $manifest -Append -NoTypeInformation -Encoding utf8 }
else { $result | Export-Csv -LiteralPath $manifest -NoTypeInformation -Encoding utf8 }
$result
