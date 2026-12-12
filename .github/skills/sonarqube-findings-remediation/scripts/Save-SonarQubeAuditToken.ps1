[CmdletBinding()]
param(
    [string]$TokenPath = (Join-Path $env:LOCALAPPDATA 'SonarQube\Secrets\MTM_Waitlist_Audit.dpapi')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$directory = Split-Path -Parent $TokenPath
New-Item -ItemType Directory -Force -Path $directory | Out-Null

Write-Host 'Enter a dedicated SonarQube User-type token with Browse permission on the target project.'
Write-Host 'Do not use the Project Analysis token used by the .NET scanner unless it also has Browse permission.'
$secureToken = Read-Host 'SonarQube audit token' -AsSecureString
if ($secureToken.Length -eq 0) {
    $secureToken.Dispose()
    throw 'Token cannot be empty.'
}

try {
    # ConvertFrom-SecureString uses Windows DPAPI CurrentUser protection when no key is supplied.
    $encrypted = ConvertFrom-SecureString -SecureString $secureToken
    [IO.File]::WriteAllText($TokenPath, $encrypted, [Text.Encoding]::ASCII)

    # Restrict the directory to the current user, LocalSystem, and local Administrators.
    $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    & icacls.exe $directory /inheritance:r | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not disable inherited ACLs on the secret directory.' }
    & icacls.exe $directory /grant:r "*${sid}:(OI)(CI)F" '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not set the secret directory ACL.' }

    # Restrict the existing token file explicitly as well as its parent directory.
    & icacls.exe $TokenPath /inheritance:r | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not disable inherited ACLs on the token file.' }
    & icacls.exe $TokenPath /grant:r "*${sid}:F" '*S-1-5-18:F' '*S-1-5-32-544:F' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not set the token file ACL.' }

    # Verify DPAPI decryption succeeds without printing the token.
    $roundTrip = ConvertTo-SecureString -String ([IO.File]::ReadAllText($TokenPath).Trim())
    if ($roundTrip.Length -eq 0) { throw 'Encrypted token verification returned an empty value.' }
    $roundTrip.Dispose()

    Write-Host 'Audit token encrypted and verified.'
    Write-Host "Path: $TokenPath"
    Write-Host 'Protection: Windows DPAPI CurrentUser'
    Write-Host 'Token value was not displayed.'
}
finally {
    $secureToken.Dispose()
    $encrypted = $null
}
