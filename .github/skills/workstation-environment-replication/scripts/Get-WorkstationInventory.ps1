<#
.SYNOPSIS
Collect read-only workstation inventory.

.DESCRIPTION
Captures OS, hardware, software registry entries, SDKs, runtimes, safe environment settings, PATH, VS Code extensions, and selected command outputs into JSON and Markdown reports.

.EXAMPLE
Get-Help .\Get-WorkstationInventory.ps1 -Full

.NOTES
Run source-side scripts only within their documented read-only/output boundaries. Installation and configuration helpers are destination-only and require explicit approval plus -Apply.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Low')]
param(
    [string]$OutputDirectory = (Join-Path (Get-Location) 'Sonicqube_Setup/Reports/Source'),
    [switch]$IncludeWingetExport
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-CommandCapture {
    param([Parameter(Mandatory)][string]$Name, [string[]]$Arguments = @())
    $command = Get-Command $Name -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $command) { return [pscustomobject]@{ Available = $false; Path = $null; Output = $null; ExitCode = $null } }
    try {
        $output = (& $command.Source @Arguments 2>&1 | Out-String).Trim()
        $code = $LASTEXITCODE
        return [pscustomobject]@{ Available = $true; Path = $command.Source; Output = $output; ExitCode = $code }
    } catch {
        return [pscustomobject]@{ Available = $true; Path = $command.Source; Output = $_.Exception.Message; ExitCode = -1 }
    }
}

function Get-RegistryValue {
    param($Entry, [string]$Name)
    $property = $Entry.PSObject.Properties[$Name]
    if ($property) { return $property.Value }
    return $null
}

function Get-InstalledSoftwareInventory {
    $uninstallRoots = @(
        'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*'
    )
    foreach ($root in $uninstallRoots) {
        if (Test-Path $root) {
            # Strict mode throws on a missing property, and many uninstall keys carry only some of these.
            Get-ItemProperty -Path $root -ErrorAction SilentlyContinue |
                ForEach-Object {
                    $displayName = Get-RegistryValue -Entry $_ -Name 'DisplayName'
                    if ($displayName) {
                        [pscustomobject]@{
                            DisplayName     = $displayName
                            DisplayVersion  = Get-RegistryValue -Entry $_ -Name 'DisplayVersion'
                            Publisher       = Get-RegistryValue -Entry $_ -Name 'Publisher'
                            InstallDate     = Get-RegistryValue -Entry $_ -Name 'InstallDate'
                            InstallLocation = Get-RegistryValue -Entry $_ -Name 'InstallLocation'
                        }
                    }
                }
        }
    }
}

function Get-SafeEnvironmentInventory {
    $safeNames = @(
        'DOTNET_ROOT','DOTNET_ROOT_X64','JAVA_HOME','NVM_HOME','NVM_SYMLINK',
        'UV_CACHE_DIR','UV_TOOL_DIR','UV_PYTHON_INSTALL_DIR','MYSQL_HOME',
        'PROGRAMFILES','PROGRAMFILES(X86)','LOCALAPPDATA','APPDATA','USERPROFILE'
    )
    $items = foreach ($name in $safeNames) {
        $value = [Environment]::GetEnvironmentVariable($name, 'Process')
        if ($null -ne $value) { [pscustomobject]@{ Name=$name; Value=$value } }
    }
    $items
}

function Get-VSCodeExtensions {
    $result = Get-CommandCapture -Name 'code' -Arguments @('--list-extensions','--show-versions')
    if ($result.Available -and $result.Output) { return @($result.Output -split "`r?`n" | Where-Object { $_.Trim() }) }
    return @()
}

$capturedCommands = [ordered]@{}
$checks = [ordered]@{
    pwsh = @('--version'); dotnet = @('--info'); dotnetSdks = @('--list-sdks'); dotnetRuntimes = @('--list-runtimes')
    dotnetWorkloads = @('workload','list'); dotnetGlobalTools = @('tool','list','--global')
    winget = @('--version'); wingetList = @('list'); git = @('--version'); gh = @('--version')
    code = @('--version'); node = @('--version'); npm = @('--version'); npmGlobals = @('list','--global','--depth=0')
    nvm = @('version'); python = @('-c','import sys; print(sys.version); print(sys.executable)')
    pythonPackages = @('-m','pip','list','--format=json'); uv = @('--version'); uvTools = @('tool','list')
    pandoc = @('--version'); typst = @('--version'); mysql = @('--version'); docker = @('--version')
    wsl = @('--status'); java = @('-version'); copilot = @('--version')
    specify = @('--version'); csharpier = @('--version'); mmdc = @('--version')
    dotnetSonarScanner = @('--version'); dotnetCoverage = @('--version')
}
foreach ($name in $checks.Keys) {
    $exe = switch ($name) {
        'dotnetSdks' { 'dotnet' } 'dotnetRuntimes' { 'dotnet' } 'dotnetWorkloads' { 'dotnet' } 'dotnetGlobalTools' { 'dotnet' }
        'wingetList' { 'winget' } 'npmGlobals' { 'npm' } 'pythonPackages' { 'python' } 'uvTools' { 'uv' }
        'dotnetSonarScanner' { 'dotnet-sonarscanner' } 'dotnetCoverage' { 'dotnet-coverage' }
        default { $name }
    }
    $capturedCommands[$name] = Get-CommandCapture -Name $exe -Arguments $checks[$name]
}

$os = Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue
$computer = Get-CimInstance Win32_ComputerSystem -ErrorAction SilentlyContinue
$cpu = Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1
$bios = Get-CimInstance Win32_BIOS -ErrorAction SilentlyContinue | Select-Object -First 1
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$visualStudio = $null
if (Test-Path -LiteralPath $vswhere) {
    $visualStudio = Get-CommandCapture -Name $vswhere -Arguments @('-all','-products','*','-format','json')
}

$machinePath = [Environment]::GetEnvironmentVariable('Path','Machine')
$userPath = [Environment]::GetEnvironmentVariable('Path','User')
$pathReport = [pscustomobject]@{
    Machine = @($machinePath -split ';' | Where-Object { $_ })
    User = @($userPath -split ';' | Where-Object { $_ })
}

$inventory = [ordered]@{
    GeneratedAt = (Get-Date).ToString('o')
    ComputerName = $env:COMPUTERNAME
    UserProfile = $env:USERPROFILE
    UserName = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
    OS = [pscustomobject]@{ Caption=$os.Caption; Version=$os.Version; BuildNumber=$os.BuildNumber; OSArchitecture=$os.OSArchitecture; InstallDate=$os.InstallDate }
    Hardware = [pscustomobject]@{ Manufacturer=$computer.Manufacturer; Model=$computer.Model; TotalPhysicalMemoryBytes=$computer.TotalPhysicalMemory; CPU=$cpu.Name; LogicalProcessors=$computer.NumberOfLogicalProcessors; BIOSVersion=$bios.SMBIOSBIOSVersion }
    PowerShell = [pscustomobject]@{ Version=$PSVersionTable.PSVersion.ToString(); Edition=$PSVersionTable.PSEdition; Profile=$PROFILE }
    PATH = $pathReport
    SafeEnvironmentVariables = @(Get-SafeEnvironmentInventory)
    InstalledSoftware = @(Get-InstalledSoftwareInventory | Sort-Object DisplayName,DisplayVersion -Unique)
    VSCodeExtensions = @(Get-VSCodeExtensions)
    VisualStudio = $visualStudio
    Commands = $capturedCommands
}

if (-not (Test-Path -LiteralPath $OutputDirectory)) {
    if ($PSCmdlet.ShouldProcess($OutputDirectory, 'Create inventory output directory')) {
        New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
    }
}

$jsonPath = Join-Path $OutputDirectory 'inventory.json'
$mdPath = Join-Path $OutputDirectory 'inventory.md'
if ($PSCmdlet.ShouldProcess($jsonPath, 'Write workstation inventory JSON')) {
    $inventory | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $jsonPath -Encoding utf8
}

$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add('# Live workstation inventory')
$lines.Add('')
$lines.Add("Generated: $($inventory.GeneratedAt)")
$lines.Add("Computer: $($inventory.ComputerName)")
$lines.Add("User profile: $($inventory.UserProfile)")
$lines.Add("OS: $($os.Caption) $($os.Version) (build $($os.BuildNumber), $($os.OSArchitecture))")
$lines.Add("Hardware: $($computer.Manufacturer) $($computer.Model); $([math]::Round($computer.TotalPhysicalMemory/1GB,1)) GB RAM; $($cpu.Name)")
$lines.Add('')
$lines.Add('## Command checks')
foreach ($key in $capturedCommands.Keys) {
    $item = $capturedCommands[$key]
    $lines.Add("### $key")
    $lines.Add("- Available: $($item.Available)")
    if ($item.Path) { $lines.Add("- Executable: ``$($item.Path)``") }
    if ($null -ne $item.ExitCode) { $lines.Add("- Exit code: $($item.ExitCode)") }
    if ($item.Output) { $lines.Add('```text'); $lines.Add($item.Output); $lines.Add('```') }
    $lines.Add('')
}
$lines.Add('## VS Code extensions')
$lines.Add('')
foreach ($extension in $inventory.VSCodeExtensions) { $lines.Add("- $extension") }
$lines.Add('')
$lines.Add('## Installed software')
$lines.Add('')
$lines.Add('| Product | Version | Publisher | Install location |')
$lines.Add('|---|---|---|---|')
foreach ($app in $inventory.InstalledSoftware) {
    $name = ([string]$app.DisplayName).Replace('|','\|')
    $version = ([string]$app.DisplayVersion).Replace('|','\|')
    $publisher = ([string]$app.Publisher).Replace('|','\|')
    $location = ([string]$app.InstallLocation).Replace('|','\|')
    $lines.Add("| $name | $version | $publisher | $location |")
}
$lines.Add('')
$lines.Add('> Environment variable values are limited to a safe allowlist. No credential values, session stores, or secret stores are collected.')
if ($PSCmdlet.ShouldProcess($mdPath, 'Write workstation inventory Markdown')) {
    $lines | Set-Content -LiteralPath $mdPath -Encoding utf8
}

if ($IncludeWingetExport -and $capturedCommands.winget.Available) {
    $exportPath = Join-Path $OutputDirectory 'winget-export.json'
    if ($PSCmdlet.ShouldProcess($exportPath, 'Export winget package inventory (not an installer)')) {
        & winget export --output $exportPath --accept-source-agreements 2>&1 | Out-String | Write-Verbose
    }
}

Write-Host "Inventory written to: $OutputDirectory"
