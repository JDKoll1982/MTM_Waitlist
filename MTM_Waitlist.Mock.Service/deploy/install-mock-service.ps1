<#
.SYNOPSIS
    Installs or redeploys MTM_Waitlist.Mock.Service onto the Infor Visual / MySQL cache host.

.DESCRIPTION
    One idempotent deployment step for the host half of the Module_Mock cached fallback. It:

      0. asks what you are trying to do, when it is run with no argument at all (see GUIDED MODE below);
      1. asks for the MySQL and Infor Visual details it needs, when they are not already configured, and then
         reports what this machine can reach - whether it is the cache host, whether Infor Visual answers, and
         whether the MySQL host answers (see CONFIGURATION and ANY HOST below);
      2. stops the running service process, if any;
      3. deletes the previous deployment folder (state under %LOCALAPPDATA% is kept unless -PurgeState);
      4. publishes (with -Publish) and/or copies the publish output to the install folder;
      5. verifies the copied deployment is complete and self-contained;
      6. installs and verifies the environment secrets the service resolves at runtime;
      6b. reports the Windows Firewall state for the API port and, when you say yes and the run is elevated,
         creates the inbound allow rule other machines need to call the API;
      7. starts the service and health-checks it (tray-only, port bound, API refusing unauthenticated
         calls, single-instance redirect);
      8. puts one shortcut on the operator's desktop that opens the service's control prompt - show the
         window, restart, or shut down - replacing any shortcut of that name so a redeploy cannot leave a
         stale target behind;
      9. prints a PASS/FAIL summary and exits non-zero if anything failed.

    The equivalent manual procedure is docs/operations/operations-mock-service-deploy-and-run.md sections 2-4; that file
    remains the narrative authority, this script is the executable form of it.

.GUIDED MODE - NO ARGUMENT
    Run this file with NO argument (double-click it, right-click - Run with PowerShell, or just
    `.\install-mock-service.ps1`) and it asks what you are trying to do instead of guessing: deploy,
    publish-then-deploy, install to another folder, or a clean sweep that also deletes the service's stored
    state. It then asks the four independent questions (publish, secrets, start and health-check, shortcut)
    and one destructive one (delete the stored state), shows a summary with the equivalent command line, and
    waits for a yes/no before touching anything.

    **Passing ANY argument skips this guided flow**, so the scriptable path and the hand-run path are the
    same code with the same exit codes. `-NonInteractive` is the explicit way to say "no prompts at all, use
    what is already configured" when no other argument is needed. Without it, the configuration interview in
    section 1 still runs even when an argument was passed, because a deployment that publishes with no MySQL
    host or Visual login would just reproduce the old blank-appsettings failure.

    In guided mode the script waits for Enter after the summary, so a window that closes on exit still lets
    the result be read.

.ANY HOST - READ THIS BEFORE RUNNING
    The service installs on any machine. What it can DO there is decided by reachability, not by the
    installation: it refreshes the mtm_mock mirror only where Infor Visual answers, and backs up or restores
    only the stores it can connect to. On a machine that reaches neither, it still serves the mirror over the
    API and the tray - which is exactly what a workstation needs.

    This script therefore REPORTS rather than refuses. It never fails a deployment because the machine is not
    the cache host: the cache host is named by the MySQL host the service resolves, and a machine that is not
    it is installed as a mirror-only host with a warning that says so.

    The per-store answer is the service's own: it probes each store at startup and every minute, disables the
    work it cannot do, and reports the reason on the status surface and in `GET /api/status`.

.CONFIGURATION - WHAT THIS ASKS FOR, AND WHERE IT KEEPS IT
    appsettings.json carries no credential value any more - SEC-001 blanked every one - so this script cannot
    read the MySQL host or the Infor Visual login out of it. It resolves what is already configured the way the
    service itself does (environment first, then the file that still carries the shape, then the service's own
    settings) and then asks for what is still missing, before anything is published:

      - MySQL host, port and login, and the password through a hidden prompt;
      - the Infor Visual server, database and login, and its password the same way;
      - the API bind address and port the service listens on.

    A value already supplied by the environment is shown in brackets as the default and can be accepted with
    Enter. The answers are written to per-user environment variables - `MTM_WAITLIST_DB_CONNECTION_STRING`,
    `MTM_MYSQL_PASSWORD`, `INFOR_VISUAL_SQL_SERVER|DATABASE|USER|PASSWORD` - never to appsettings.json. The
    non-secret host details are also written to the service's own settings file so its Settings page agrees
    with the deployment instead of showing `localhost`.

    Passwords are never read from, written to, or echoed on a command line or into the repository. A
    non-interactive run (-NonInteractive) asks nothing and uses only what is already configured; anything it
    cannot resolve is reported as a warning rather than invented.

    An interactive run asks again for any password left blank. If a value the secrets step needs is still
    absent, it names each one and stops BEFORE the service is stopped or the deployment is deleted, so a run
    that cannot finish has not already taken a working service down. Answer that question Yes to install
    anyway and let the service disable the work it cannot do, or pass -SkipSecrets on a machine that must
    hold no credentials.

.REMOTE ACCESS - WHO MAY CALL THE API
    There is no shared API secret any more. T147 retired it in 2026-09-12 and step 3b deletes the DPAPI blob
    a pre-T147 install left behind. A caller names its application user in the `X-MTM-Mock-User` header, and
    the service admits it only when that user holds the `cache.refresh_api` permission in `mtm_waitlist`; an
    unreachable store refuses every caller. What a deployment has to provide is therefore reachability, not a
    credential: a MySQL connection that can read that store, a listener other machines can reach, and a
    Windows Firewall inbound allow for the API port. The firewall state is always reported; a rule is created
    only when the prompt is answered yes and only when the run is elevated.

.EXAMPLE
    # the ordinary way: ask me what I am trying to do
    .\install-mock-service.ps1

.EXAMPLE
    # the normal automation case: publish fresh, deploy, install/verify secrets, start and health-check
    pwsh -NoProfile -ExecutionPolicy Bypass -File ./deploy/install-mock-service.ps1 -Publish

.NOTES
    Run it from PowerShell 7 (pwsh). The deployment itself works from Windows PowerShell 5.1, but the step that
    proves the secrets by connecting cannot: the MySQL and SQL Server drivers are .NET 10 assemblies, and 5.1
    runs on .NET Framework and cannot load them. There the proof is reported as a SKIP naming the shell.

.EXAMPLE
    # redeploy an existing publish output without touching the service's stored state
    pwsh -NoProfile -ExecutionPolicy Bypass -File ./deploy/install-mock-service.ps1 -NonInteractive

.EXAMPLE
    # a clean sweep: also delete the service's configuration, credential and backups
    pwsh -NoProfile -ExecutionPolicy Bypass -File ./deploy/install-mock-service.ps1 -PurgeState
#>
[CmdletBinding()]
param(
    # Install folder. Must be final before the first run: a first run registers auto-start with the path it was
    # launched from. Omitted, the script chooses: the established machine-level folder when this account can
    # create it, otherwise the per-user folder - see INSTALL FOLDER below.
    [string] $TargetPath,

    # Publish output to deploy from. Defaults to the project's folder-publish profile output.
    [string] $SourcePath,

    # Expected cache host. Defaults to the MySQL host the service resolves. Used only to report whether this
    # machine IS that host; it never refuses a deployment.
    [string] $ServerHost,

    # Port the Infor Visual reachability report probes. Named instances resolve through the SQL Browser
    # service, which a TCP probe cannot see, so this is configurable rather than inferred.
    [int] $VisualPort = 1433,

    # Run `dotnet publish` (Release, win-x64-selfcontained) before copying.
    [switch] $Publish,

    # Do not set or verify the environment secrets.
    [switch] $SkipSecrets,

    # Do not start the service or run the health checks.
    [switch] $SkipServiceStart,

    # Also delete %LOCALAPPDATA%\MTM_Waitlist.Mock.Service - configuration, backups and run records.
    [switch] $PurgeState,

    # The desktop that receives the restart shortcut. Hardcoded to the operator account by owner decision.
    [string] $DesktopPath = 'C:\Users\jkoll\Desktop',

    # Additional desktops that also receive the shortcut, best effort: a profile that is not on this machine
    # is skipped and an unwritable folder is a warning, never a failure. Hardcoded to the second operator
    # profile by owner request (the agent's notes record jkoll at work, johnk at home).
    [string[]] $AdditionalDesktopPaths = @('C:\Users\johnk\Desktop'),

    # Do not create or replace the desktop shortcut.
    [switch] $SkipDesktopShortcut,

    # Skip every prompt, including the configuration interview, even when no other argument is passed.
    # Use it for automation on a machine whose environment variables are already set.
    [switch] $NonInteractive,

    # Seconds to wait for the service to start listening.
    [int] $HealthCheckTimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$projectPath = Join-Path $repoRoot 'MTM_Waitlist.Mock.Service\MTM_Waitlist.Mock.Service.csproj'
$serviceExeName = 'MTM_Waitlist.Mock.Service.exe'
$processName = 'MTM_Waitlist.Mock.Service'
$runKeyPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$runValueName = 'MTM_Waitlist.Mock.Service'
$stateRoot = Join-Path $env:LOCALAPPDATA 'MTM_Waitlist.Mock.Service'
$apiPort = 5760
$controlScriptName = 'mock-service-control.ps1'
# The pane's Status entry uses a BitmapIcon, so the PNG has to ship with the app. Without it the icon
# silently renders as nothing rather than failing loudly, so the deploy guards treat it as required.
$statusIconRelativePath = 'Assets\Icons\service-status.png'

if (-not $SourcePath) {
    $SourcePath = Join-Path $repoRoot 'MTM_Waitlist.Mock.Service\bin\publish\win-x64'
}

$script:results = [System.Collections.Generic.List[object]]::new()

# Set by the guided workflow below; read by the summary so a window that was opened by double-clicking the
# script is not closed before the result can be read.
$script:guidedMode = $false

function Add-Result {
    param([string] $Step, [string] $Status, [string] $Detail)
    $script:results.Add([pscustomobject]@{ Step = $Step; Status = $Status; Detail = $Detail })
    $colour = switch ($Status) { 'PASS' { 'Green' } 'FAIL' { 'Red' } default { 'Yellow' } }
    Write-Host ("  [{0}] {1,-28} {2}" -f $Status, $Step, $Detail) -ForegroundColor $colour
}

function Stop-Deployment {
    param([string] $Message, [int] $ExitCode)
    Write-Host ''
    Write-Host $Message -ForegroundColor Red
    Write-Host ''
    Write-Host '=== SUMMARY ===' -ForegroundColor Cyan
    $script:results | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
    Wait-GuidedClose
    exit $ExitCode
}

function Test-Failed {
    return [bool]($script:results | Where-Object { $_.Status -eq 'FAIL' })
}

function Test-TcpEndpoint {
    param([string] $HostName, [int] $Port, [int] $TimeoutMilliseconds = 3000)

    if (-not $HostName) { return $false }

    $client = $null
    try {
        $client = [System.Net.Sockets.TcpClient]::new()
        $connect = $client.ConnectAsync($HostName, $Port)
        if (-not $connect.Wait($TimeoutMilliseconds)) { return $false }
        return $client.Connected
    }
    catch {
        return $false
    }
    finally {
        if ($client) { $client.Dispose() }
    }
}

# ---------------------------------------------------------------------------------------------
# Install folder
#
# The installed location is a machine-level folder, which is right on the cache host where the service is
# installed once for the machine. It is not always usable: an account may not be able to create it, and a
# service that runs per user belongs in a per-user folder anyway. So the default is RESOLVED rather than
# assumed, by testing whether this account can actually create the folder it intends to use, and the choice
# and the reason are reported in the banner so nobody has to guess which one is in play.
# ---------------------------------------------------------------------------------------------
$establishedInstallFolder = 'C:\Services\MTM_Waitlist.Mock.Service'
$perUserInstallFolder = Join-Path $env:LOCALAPPDATA 'Programs\MTM_Waitlist.Mock.Service'

$targetPathGiven = [bool]$PSBoundParameters['TargetPath']
$targetPathSource = 'given with -TargetPath'

function Test-CanUseFolder {
    param([string] $Path)

    if ([string]::IsNullOrWhiteSpace($Path)) { return $false }

    try {
        New-Item -ItemType Directory -Path $Path -Force -ErrorAction Stop | Out-Null
        return $true
    }
    catch {
        return $false
    }
}

# ---------------------------------------------------------------------------------------------
# Is the publish output stale?
#
# Deploying what is already on disk is the fast path, and it is the right one when the output is current.
# It is the wrong one the moment a source or asset changes - the copy succeeds, the deployment validates,
# and the missing piece only shows up as a FAIL in step 5 or as a service that cannot find its icon. So the
# question is answered before the copy, and the guided workflow defaults to rebuilding when the answer is yes.
# ---------------------------------------------------------------------------------------------
function Test-PublishOutputStale {
    param([string] $OutputPath)

    if (-not (Test-Path $OutputPath)) { return $true }

    # Missing content is unambiguous: the output cannot be current if it does not hold the files the project
    # says must ship beside the app.
    foreach ($requiredInOutput in @($serviceExeName, 'Assets\mock-service.ico', $statusIconRelativePath)) {
        if (-not (Test-Path (Join-Path $OutputPath $requiredInOutput))) { return $true }
    }

    $newestSource = Get-ChildItem -Path (Join-Path $repoRoot 'MTM_Waitlist.Mock.Service') -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object {
            $_.Extension -in @('.cs', '.xaml', '.resw', '.csproj', '.ico', '.png', '.json', '.ps1') `
                -and $_.Name -ne 'install-mock-service.ps1' `
                -and $_.FullName -notmatch '\\(bin|obj)\\'
        } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1

    $newestOutput = Get-ChildItem -Path $OutputPath -Recurse -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1

    if (-not $newestSource -or -not $newestOutput) { return $false }

    return $newestSource.LastWriteTime -gt $newestOutput.LastWriteTime
}

if ($targetPathGiven) {
    if (-not (Test-CanUseFolder $TargetPath)) {
        Stop-Deployment @"
The install folder cannot be created by this account.

  requested      : $TargetPath
  default instead: $establishedInstallFolder when this machine can create it, otherwise $perUserInstallFolder

Pass a folder this account can write to, or leave -TargetPath off and let the script choose.
"@ 3
    }
}
elseif (Test-Path $establishedInstallFolder) {
    # An existing deployment is never moved: auto-start, the shortcut and the control script all point at it.
    $TargetPath = $establishedInstallFolder
    $targetPathSource = 'default - an existing deployment is already here'
}
elseif (Test-CanUseFolder $establishedInstallFolder) {
    $TargetPath = $establishedInstallFolder
    $targetPathSource = 'default - the machine-level location'
}
else {
    $TargetPath = $perUserInstallFolder
    $targetPathSource = "default - $establishedInstallFolder cannot be created by this account, so the per-user folder is used"

    if (-not (Test-CanUseFolder $TargetPath)) {
        Stop-Deployment @"
No install folder could be used.

  neither '$establishedInstallFolder'
  nor     '$TargetPath'
  could be created by this account. Pass one it can write to with -TargetPath.
"@ 3
    }
}

$resolvedTargetPath = $TargetPath

# ---------------------------------------------------------------------------------------------
# Guided workflow
#
# Running the script with NO argument asks what you are trying to do and builds the same parameter set the
# command line would have. Passing ANY argument skips it entirely, so the scriptable and the
# double-click path are the same code with the same exit codes.
# ---------------------------------------------------------------------------------------------

function Wait-GuidedClose {
    if (-not $script:guidedMode) { return }

    Write-Host ''
    [void](Read-Host 'Press Enter to close')
}

function Read-GuidedChoice {
    param(
        [string] $Caption,
        [string] $Message,
        [System.Management.Automation.Host.ChoiceDescription[]] $Choices,
        [int] $Default = 0
    )

    return $Host.UI.PromptForChoice($Caption, $Message, $Choices, $Default)
}

function Read-GuidedYesNo {
    param([string] $Caption, [string] $Message, [bool] $DefaultYes = $true)

    $choices = @(
        [System.Management.Automation.Host.ChoiceDescription]::new('&Yes', 'Yes'),
        [System.Management.Automation.Host.ChoiceDescription]::new('&No', 'No')
    )

    $default = if ($DefaultYes) { 0 } else { 1 }

    return (Read-GuidedChoice -Caption $Caption -Message $Message -Choices $choices -Default $default) -eq 0
}

function Get-GuidedCommandLine {
    $parts = @('.\install-mock-service.ps1')

    foreach ($pair in @(
        @{ Given = $Publish; Flag = '-Publish' },
        @{ Given = $PurgeState; Flag = '-PurgeState' },
        @{ Given = $SkipSecrets; Flag = '-SkipSecrets' },
        @{ Given = $SkipServiceStart; Flag = '-SkipServiceStart' },
        @{ Given = $SkipDesktopShortcut; Flag = '-SkipDesktopShortcut' }))
    {
        if ($pair.Given) { $parts += $pair.Flag }
    }

    if ($TargetPath -ne $resolvedTargetPath) {
        $parts += "-TargetPath '$TargetPath'"
    }

    return ($parts -join ' ')
}

# Guided mode needs a console that can answer a prompt. A redirected stdin cannot, so it falls through to the
# non-interactive defaults rather than failing on a prompt nobody can see.
$canPrompt = [Environment]::UserInteractive
if ($canPrompt) {
    try { $canPrompt = -not [Console]::IsInputRedirected }
    catch { $canPrompt = $false }
}

# ---------------------------------------------------------------------------------------------
# Required configuration
#
# SEC-001 blanked every credential value in appsettings.json, so the MySQL host and the Infor Visual login
# cannot be read out of it any more. This resolves what is already configured the way the service itself
# resolves it - environment first, then the file that still carries the shape, then the service's own saved
# settings - and asks for anything still missing before anything is published. Passwords arrive only through a
# hidden prompt or the environment; this file carries no credential value of its own.
# ---------------------------------------------------------------------------------------------
$appSettingsPath = Join-Path $repoRoot 'appsettings.json'
$serviceConfigurationPath = Join-Path $stateRoot 'service-configuration.json'
$script:configuration = $null
$script:configurationResolved = $false
$script:missingConfiguration = @()

function Get-JsonPropertyValue {
    param($Object, [string] $Name)

    if ($null -eq $Object) { return $null }
    $property = $Object.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return $property.Value
}

function Get-ConfigurationValue {
    param([string] $EnvironmentName, [string] $FileValue, [string] $SettingsValue)

    $environmentValue = if ($EnvironmentName) { [Environment]::GetEnvironmentVariable($EnvironmentName) } else { $null }
    if (-not [string]::IsNullOrWhiteSpace($environmentValue)) { return $environmentValue.Trim() }
    if (-not [string]::IsNullOrWhiteSpace($FileValue)) { return $FileValue.Trim() }
    if (-not [string]::IsNullOrWhiteSpace($SettingsValue)) { return $SettingsValue.Trim() }
    return $null
}

function Read-ConfigurationValue {
    param([string] $Prompt, [string] $Default)

    $shown = if ([string]::IsNullOrWhiteSpace($Default)) { '' } else { " [$Default]" }

    while ($true) {
        $answer = Read-Host "$Prompt$shown"
        if (-not [string]::IsNullOrWhiteSpace($answer)) { return $answer.Trim() }
        if (-not [string]::IsNullOrWhiteSpace($Default)) { return $Default }

        # An empty answer with no default means "leave this unset". Saying so out loud is better than
        # accepting a blank value that fails later with a message that does not name the field.
        $confirm = Read-Host '  Nothing entered. Leave this unset? [y/N]'
        if ($confirm -match '^(y|yes)$') { return $null }
    }
}

function Read-ConfigurationPort {
    param([string] $Prompt, [int] $Default)

    while ($true) {
        $answer = Read-Host "$Prompt [$Default]"
        if ([string]::IsNullOrWhiteSpace($answer)) { return $Default }

        $parsed = 0
        if ([int]::TryParse($answer.Trim(), [ref] $parsed) -and $parsed -ge 1 -and $parsed -le 65535) { return $parsed }
        Write-Host '  Enter a port between 1 and 65535.' -ForegroundColor Yellow
    }
}

function Read-ConfigurationSecret {
    param([string] $Prompt, [string] $Current)

    $hint = if ([string]::IsNullOrWhiteSpace($Current)) {
        ' [input is hidden; Enter leaves it unset]'
    }
    else {
        ' [input is hidden; Enter keeps the current value]'
    }

    $secure = Read-Host "$Prompt$hint" -AsSecureString
    if ($null -eq $secure -or $secure.Length -eq 0) { return $Current }

    return [System.Net.NetworkCredential]::new('', $secure).Password
}

# The pieces the secrets step cannot invent. A connection string with no login, or a Visual login with no
# password, is not a smaller configuration - it is the same "installed but cannot sign in" failure one step
# later, which is why the run asks for them and, when it cannot ask, stops before it changes anything.
function Get-MissingConfigurationParts {
    param(
        [string] $MySqlServer,
        [int] $MySqlPort,
        [string] $MySqlUser,
        [string] $MySqlPassword,
        [string] $VisualServer,
        [string] $VisualUser,
        [string] $VisualPassword
    )

    $missing = [System.Collections.Generic.List[string]]::new()
    if ([string]::IsNullOrWhiteSpace($MySqlServer)) { $missing.Add('MySQL host') }
    if ($MySqlPort -lt 1) { $missing.Add('MySQL port') }
    if ([string]::IsNullOrWhiteSpace($MySqlUser)) { $missing.Add('MySQL user') }
    if ([string]::IsNullOrEmpty($MySqlPassword)) { $missing.Add('MySQL password') }
    if ([string]::IsNullOrWhiteSpace($VisualServer)) { $missing.Add('Infor Visual server') }
    if ([string]::IsNullOrWhiteSpace($VisualUser)) { $missing.Add('Infor Visual user') }
    if ([string]::IsNullOrEmpty($VisualPassword)) { $missing.Add('Infor Visual password') }

    # A caller must collect this with @(): PowerShell unrolls a returned collection, so no missing parts arrives
    # as $null and one arrives as a plain string, and .Count on either one throws under Set-StrictMode.
    return $missing.ToArray()
}

function Resolve-RequiredConfiguration {
    $appSettings = $null
    if (Test-Path $appSettingsPath) {
        try { $appSettings = Get-Content $appSettingsPath -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop }
        catch { $appSettings = $null }
    }

    $serviceSettings = $null
    if (Test-Path $serviceConfigurationPath) {
        try { $serviceSettings = Get-Content $serviceConfigurationPath -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop }
        catch { $serviceSettings = $null }
    }

    $waitlistOptions = Get-JsonPropertyValue $appSettings 'WaitlistDatabaseOptions'
    $visualOptions = Get-JsonPropertyValue $appSettings 'InforVisualDatabaseOptions'
    $savedMySql = Get-JsonPropertyValue $serviceSettings 'MySqlConnection'
    $savedVisual = Get-JsonPropertyValue $serviceSettings 'VisualSource'
    $savedApi = Get-JsonPropertyValue $serviceSettings 'Api'

    # MySQL: a complete connection string (environment first, then the file that still carries the shape) is
    # parsed into its parts, and anything it does not carry falls back to the service's own saved settings.
    $connectionString = [Environment]::GetEnvironmentVariable('MTM_WAITLIST_DB_CONNECTION_STRING')
    if ([string]::IsNullOrWhiteSpace($connectionString)) {
        $connectionString = Get-JsonPropertyValue $waitlistOptions 'ConnectionString'
    }

    $mysqlServer = $null
    $mysqlPort = 0
    $mysqlUser = $null
    $mysqlPassword = $null

    if (-not [string]::IsNullOrWhiteSpace($connectionString)) {
        $mysqlServer = ([regex]::Match($connectionString, '(?i)Server=([^;]+)')).Groups[1].Value
        $portMatch = [regex]::Match($connectionString, '(?i)Port=([0-9]+)')
        if ($portMatch.Success) { $mysqlPort = [int]$portMatch.Groups[1].Value }
        $mysqlUser = ([regex]::Match($connectionString, '(?i)User\s?Id=([^;]+)')).Groups[1].Value
        $mysqlPassword = ([regex]::Match($connectionString, '(?i)Password=([^;]*)')).Groups[1].Value
        if ([string]::IsNullOrWhiteSpace($mysqlPassword)) { $mysqlPassword = $null }
    }

    if ([string]::IsNullOrWhiteSpace($mysqlServer)) { $mysqlServer = Get-JsonPropertyValue $savedMySql 'Server' }
    if ($mysqlPort -eq 0) {
        $savedPort = Get-JsonPropertyValue $savedMySql 'Port'
        if ($savedPort) { $mysqlPort = [int]$savedPort }
    }
    if ([string]::IsNullOrWhiteSpace($mysqlUser)) { $mysqlUser = Get-JsonPropertyValue $savedMySql 'UserId' }
    if ([string]::IsNullOrWhiteSpace($mysqlPassword)) {
        $mysqlPassword = [Environment]::GetEnvironmentVariable('MTM_MYSQL_PASSWORD')
        if ([string]::IsNullOrWhiteSpace($mysqlPassword)) { $mysqlPassword = $null }
    }
    if ($mysqlPort -eq 0) { $mysqlPort = 3306 }

    $visualServer = Get-ConfigurationValue 'INFOR_VISUAL_SQL_SERVER' (Get-JsonPropertyValue $visualOptions 'Server') (Get-JsonPropertyValue $savedVisual 'Server')
    $visualDatabase = Get-ConfigurationValue 'INFOR_VISUAL_SQL_DATABASE' (Get-JsonPropertyValue $visualOptions 'Database') (Get-JsonPropertyValue $savedVisual 'Database')
    $visualUser = Get-ConfigurationValue 'INFOR_VISUAL_SQL_USER' (Get-JsonPropertyValue $visualOptions 'User') (Get-JsonPropertyValue $savedVisual 'UserId')
    $visualPassword = [Environment]::GetEnvironmentVariable('INFOR_VISUAL_SQL_PASSWORD')
    if ([string]::IsNullOrWhiteSpace($visualPassword)) { $visualPassword = Get-JsonPropertyValue $visualOptions 'Password' }
    if ([string]::IsNullOrWhiteSpace($visualPassword)) { $visualPassword = $null }

    $apiBindAddress = Get-JsonPropertyValue $savedApi 'BindAddress'
    if ([string]::IsNullOrWhiteSpace($apiBindAddress)) { $apiBindAddress = '0.0.0.0' }
    $apiPortValue = Get-JsonPropertyValue $savedApi 'Port'
    if (-not $apiPortValue) { $apiPortValue = 5760 }
    $apiPortValue = [int]$apiPortValue

    $allowFirewall = $false

    if (-not $NonInteractive -and $canPrompt) {
        Write-Host ''
        Write-Host '--- configuration ---' -ForegroundColor Cyan
        Write-Host '  Press Enter to accept the value in brackets. Nothing is published until these are answered.' -ForegroundColor Gray
        Write-Host ''

        $mysqlServer = Read-ConfigurationValue -Prompt 'MySQL host' -Default $(if ($mysqlServer) { $mysqlServer } else { '172.16.1.104' })
        $mysqlPort = Read-ConfigurationPort -Prompt 'MySQL port' -Default $mysqlPort
        $mysqlUser = Read-ConfigurationValue -Prompt 'MySQL user' -Default $(if ($mysqlUser) { $mysqlUser } else { 'root' })
        if (-not $SkipSecrets) {
            $mysqlPassword = Read-ConfigurationSecret -Prompt 'MySQL password' -Current $mysqlPassword
        }

        Write-Host ''
        $visualServer = Read-ConfigurationValue -Prompt 'Infor Visual server' -Default $(if ($visualServer) { $visualServer } else { 'VISUAL' })
        $visualDatabase = Read-ConfigurationValue -Prompt 'Infor Visual database' -Default $(if ($visualDatabase) { $visualDatabase } else { 'MTMFG' })
        $visualUser = Read-ConfigurationValue -Prompt 'Infor Visual user' -Default $(if ($visualUser) { $visualUser } else { 'SHOP2' })
        if (-not $SkipSecrets) {
            $visualPassword = Read-ConfigurationSecret -Prompt 'Infor Visual password' -Current $visualPassword
        }

        Write-Host ''
        $apiBindAddress = Read-ConfigurationValue -Prompt 'API bind address' -Default $apiBindAddress
        $apiPortValue = Read-ConfigurationPort -Prompt 'API port' -Default $apiPortValue

        # 0.0.0.0 or a LAN address is what lets another machine call the service, so that is the case where the
        # firewall question is worth asking. A loopback-only listener needs no rule and gets no question.
        $loopbackOnly = $apiBindAddress -in @('127.0.0.1', 'localhost')
        if (-not $loopbackOnly) {
            $allowFirewall = Read-GuidedYesNo `
                -Caption 'Remote access' `
                -Message "Other computers can only call the API when Windows Firewall allows inbound TCP $apiPortValue. Create that allow rule after the copy? (It needs an elevated run; an unelevated or refused attempt is reported, never fatal.)" `
                -DefaultYes $true
        }

        Write-Host ''
    }

    # A password the operator left blank is asked for again, by name, once. The questions above offer a default
    # for every non-secret field, so the only things that can still be absent are the two passwords - and a blank
    # one is not a smaller configuration, it is a store the service cannot sign in to.
    if (-not $SkipSecrets -and -not $NonInteractive -and $canPrompt) {
        $stillMissing = @(Get-MissingConfigurationParts $mysqlServer $mysqlPort $mysqlUser $mysqlPassword $visualServer $visualUser $visualPassword)
        if ($stillMissing.Count -gt 0) {
            Write-Host ''
            Write-Host ('  Still needed for the secrets step: ' + ($stillMissing -join ', ')) -ForegroundColor Yellow

            if ($stillMissing -contains 'MySQL password') {
                $mysqlPassword = Read-ConfigurationSecret -Prompt 'MySQL password (required to sign in)' -Current $mysqlPassword
            }
            if ($stillMissing -contains 'Infor Visual password') {
                $visualPassword = Read-ConfigurationSecret -Prompt 'Infor Visual password (required to sign in)' -Current $visualPassword
            }

            Write-Host ''
        }
    }

    # What is still absent, recorded so the run can say so before it stops a service or deletes a deployment.
    $script:missingConfiguration = @(
        if (-not $SkipSecrets) {
            Get-MissingConfigurationParts $mysqlServer $mysqlPort $mysqlUser $mysqlPassword $visualServer $visualUser $visualPassword
        }
    )

    $mysqlConnectionString = $null
    if (-not [string]::IsNullOrWhiteSpace($mysqlServer) -and -not [string]::IsNullOrWhiteSpace($mysqlUser) -and $mysqlPort -gt 0) {
        $mysqlConnectionString = "Server=$mysqlServer;Port=$mysqlPort;Database=mtm_waitlist;User Id=$mysqlUser;"
        if (-not [string]::IsNullOrEmpty($mysqlPassword)) {
            $mysqlConnectionString += "Password=$mysqlPassword;"
        }
        $mysqlConnectionString += 'AllowPublicKeyRetrieval=True;'
    }

    $script:configuration = [pscustomobject]@{
        MySqlServer           = $mysqlServer
        MySqlPort             = $mysqlPort
        MySqlUser             = $mysqlUser
        MySqlPassword         = $mysqlPassword
        MySqlConnectionString = $mysqlConnectionString
        VisualServer          = $visualServer
        VisualDatabase        = $visualDatabase
        VisualUser            = $visualUser
        VisualPassword        = $visualPassword
        ApiBindAddress        = $apiBindAddress
        ApiPort               = $apiPortValue
        AllowFirewall         = $allowFirewall
    }

    $script:configurationResolved = $true
}

function Get-MySqlSummary {
    $configuration = $script:configuration
    if (-not $configuration -or [string]::IsNullOrWhiteSpace($configuration.MySqlServer)) {
        return 'not configured - the cache and every store backup stay disabled here'
    }

    $login = if ([string]::IsNullOrWhiteSpace($configuration.MySqlUser)) { ' (no login)' } else { " as $($configuration.MySqlUser)" }
    return "$($configuration.MySqlServer):$($configuration.MySqlPort)$login"
}

function Get-VisualSummary {
    $configuration = $script:configuration
    if (-not $configuration -or [string]::IsNullOrWhiteSpace($configuration.VisualServer)) {
        return 'not configured - refresh stays disabled here'
    }

    $login = if ([string]::IsNullOrWhiteSpace($configuration.VisualUser)) { ' (no login)' } else { " as $($configuration.VisualUser)" }
    return "$($configuration.VisualServer)/$($configuration.VisualDatabase)$login"
}

if ($PSBoundParameters.Count -eq 0 -and -not $NonInteractive -and $canPrompt) {
    $script:guidedMode = $true

    Write-Host ''
    Write-Host '============================================================' -ForegroundColor Cyan
    Write-Host ' Guided deployment' -ForegroundColor Cyan
    Write-Host '============================================================' -ForegroundColor Cyan
    Write-Host ' No argument was passed, so this asks what you are trying to do.' -ForegroundColor Gray
    Write-Host ' Passing an argument skips this flow; the configuration questions are still asked unless -NonInteractive is passed.' -ForegroundColor Gray
    Write-Host ''

    $intentChoices = @(
        [System.Management.Automation.Host.ChoiceDescription]::new('&Deploy', 'Deploy the publish output that is already on disk. The service state is kept.'),
        [System.Management.Automation.Host.ChoiceDescription]::new('&Publish and deploy', 'Build a fresh Release publish output first, then deploy it.'),
        [System.Management.Automation.Host.ChoiceDescription]::new('&Clean sweep', 'Deploy and also delete ALL service state: configuration, backups and run records.'),
        [System.Management.Automation.Host.ChoiceDescription]::new('&Quit', 'Change nothing and exit.')
    )

    $intent = Read-GuidedChoice -Caption 'Deployment' -Message 'What are you trying to do?' -Choices $intentChoices -Default 0

    if ($intent -eq 3) {
        Write-Host ''
        Write-Host 'Nothing was changed.' -ForegroundColor Yellow
        Wait-GuidedClose
        exit 0
    }

    Write-Host ''

    # The folder question is asked on every path, with the resolved default already in the prompt, so the
    # default is something you can see and accept rather than something you have to know.
    while ($true) {
        $typedPath = Read-Host "Install folder [$TargetPath]"

        if ([string]::IsNullOrWhiteSpace($typedPath)) { break }

        $candidate = $typedPath.Trim()

        if (Test-CanUseFolder $candidate) {
            $TargetPath = $candidate
            $targetPathSource = 'chosen in the guided workflow'
            break
        }

        Write-Host ("  '{0}' cannot be created by this account. Try another path, or press Enter for {1}." -f $candidate, $TargetPath) -ForegroundColor Yellow
    }

    $publishRecommended = Test-PublishOutputStale -OutputPath $SourcePath

    $Publish = Read-GuidedYesNo `
        -Caption 'Build' `
        -Message $(if ($publishRecommended) {
            'Build a fresh Release publish output first? RECOMMENDED - the output on disk is missing required content or older than the project.'
        }
        else {
            'Build a fresh Release publish output first? Slower, but the deployed build is then the one in the working tree.'
        }) `
        -DefaultYes ($publishRecommended -or ($intent -eq 1))

    $SkipSecrets = -not (Read-GuidedYesNo `
        -Caption 'Secrets' `
        -Message 'Set and verify the MySQL and Infor Visual environment variables on this machine?' `
        -DefaultYes $true)

    $SkipServiceStart = -not (Read-GuidedYesNo `
        -Caption 'Service' `
        -Message 'Start the service and run the health checks once the copy is done?' `
        -DefaultYes $true)

    $SkipDesktopShortcut = -not (Read-GuidedYesNo `
        -Caption 'Shortcut' `
        -Message "Put the restart shortcut on this machine's desktops?" `
        -DefaultYes $true)

    $PurgeState = Read-GuidedYesNo `
        -Caption 'State' `
        -Message "ALSO delete the service's stored state? That removes the configuration, every backup artifact and the run records." `
        -DefaultYes ($intent -eq 2)

    Resolve-RequiredConfiguration

    Write-Host ''
    Write-Host '--- what will run ---' -ForegroundColor Cyan
    Write-Host ("  install folder : {0}" -f $TargetPath)
    Write-Host ("                   {0}" -f $targetPathSource) -ForegroundColor Gray
    Write-Host ("  publish first  : {0}" -f $(if ($Publish) { 'yes' } else { 'no - the publish output on disk is deployed as-is' }))
    Write-Host ("  secrets        : {0}" -f $(if ($SkipSecrets) { 'skipped' } else { 'set and verified' }))
    Write-Host ("  mysql host     : {0}" -f (Get-MySqlSummary))
    Write-Host ("  infor visual   : {0}" -f (Get-VisualSummary))
    Write-Host ("  API listener   : {0}:{1}" -f $script:configuration.ApiBindAddress, $script:configuration.ApiPort)
    Write-Host ("  firewall       : {0}" -f $(if (-not $script:configuration.AllowFirewall) { 'left unchanged' } else { "inbound TCP $($script:configuration.ApiPort) allow rule requested" }))
    Write-Host ("  service start  : {0}" -f $(if ($SkipServiceStart) { 'skipped' } else { 'started and health-checked' }))
    Write-Host ("  shortcut       : {0}" -f $(if ($SkipDesktopShortcut) { 'skipped' } else { 'placed on this machine' }))
    Write-Host ("  service state  : {0}" -f $(if ($PurgeState) { 'DELETED (configuration, backups, run records)' } else { 'kept' }))
    Write-Host ("  source         : {0}" -f $SourcePath)
    Write-Host ''
    Write-Host '  Equivalent command line:' -ForegroundColor Gray
    Write-Host ("    {0}" -f (Get-GuidedCommandLine)) -ForegroundColor Gray
    Write-Host ''

    if (-not (Read-GuidedYesNo -Caption 'Confirm' -Message 'Proceed with this deployment?' -DefaultYes $true)) {
        Write-Host ''
        Write-Host 'Nothing was changed.' -ForegroundColor Yellow
        Wait-GuidedClose
        exit 0
    }

    Write-Host ''
}

Write-Host ''
Write-Host '============================================================' -ForegroundColor Cyan
Write-Host ' MTM_Waitlist.Mock.Service - install / redeploy' -ForegroundColor Cyan
Write-Host '============================================================' -ForegroundColor Cyan
Write-Host "  repo    : $repoRoot"
Write-Host "  source  : $SourcePath"
Write-Host "  target  : $TargetPath"
Write-Host "            ($targetPathSource)" -ForegroundColor Gray
Write-Host ''

# ---------------------------------------------------------------------------------------------
# 1. Configuration and host disposition - what this machine can reach (never fatal)
# ---------------------------------------------------------------------------------------------
Write-Host '--- 1. configuration and host disposition ---' -ForegroundColor Cyan

if (-not $script:configurationResolved) { Resolve-RequiredConfiguration }

$configuration = $script:configuration
$mysqlHost = $configuration.MySqlServer
$mysqlPort = $configuration.MySqlPort
$visualServer = $configuration.VisualServer
$apiPort = $configuration.ApiPort

if (-not $ServerHost) { $ServerHost = $mysqlHost }

Write-Host ("  mysql        : {0}" -f (Get-MySqlSummary))
Write-Host ("  infor visual : {0}" -f (Get-VisualSummary))

# The cache-host comparison is REPORTING, not a gate: the service installs anywhere, and what it can do there
# is decided at runtime by what it can reach.
$localAddresses = @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
    Where-Object { $_.IPAddress -ne '127.0.0.1' } | Select-Object -ExpandProperty IPAddress)

if (-not $ServerHost) {
    Add-Result 'cache host' 'WARN' 'no MySQL host is known, so the cache-host comparison cannot be made - refresh and store work stay disabled until one is supplied'
}
else {
    $expectedAddresses = @($ServerHost)
    if ($ServerHost -notmatch '^\d+\.\d+\.\d+\.\d+$') {
        $expectedAddresses = @(
            try { [System.Net.Dns]::GetHostAddresses($ServerHost) | Where-Object { $_.AddressFamily -eq 'InterNetwork' } | ForEach-Object { $_.IPAddressToString } }
            catch { @() }
        )
    }

    $serverMatched = [bool](@($localAddresses | Where-Object { $expectedAddresses -contains $_ }).Count)
    Write-Host "  this machine : $([System.Net.Dns]::GetHostName())  addresses: $($localAddresses -join ', ')"
    Write-Host "  cache host   : $ServerHost  addresses: $($expectedAddresses -join ', ')"

    if ($serverMatched) {
        Add-Result 'cache host' 'PASS' "this machine is the cache host ($ServerHost)"
    }
    else {
        Add-Result 'cache host' 'WARN' "not the cache host ($ServerHost); installing as a mirror-only host - refresh and store work are enabled only where they can run"
    }
}

# Infor Visual: refresh needs it. A TCP probe is the honest expectation-setter here (the service does the real
# probe with the SQL provider); a name that does not resolve and a port that does not answer both mean the same
# thing to an operator - refresh will be disabled on this machine.
if (-not $visualServer) {
    Add-Result 'infor visual' 'WARN' 'no Infor Visual server is configured; the service disables refresh on this machine until one is supplied'
}
elseif (-not $configuration.VisualUser -or -not $configuration.VisualPassword) {
    Add-Result 'infor visual' 'WARN' "$visualServer is configured but the login is incomplete; refresh cannot connect until INFOR_VISUAL_SQL_USER and INFOR_VISUAL_SQL_PASSWORD are supplied"
}
else {
    $visualAddresses = @(
        try { [System.Net.Dns]::GetHostAddresses($visualServer) | Where-Object { $_.AddressFamily -eq 'InterNetwork' } | ForEach-Object { $_.IPAddressToString } }
        catch { @() }
    )

    $visualReachable = [bool](@($visualAddresses | Where-Object { Test-TcpEndpoint -HostName $_ -Port $VisualPort }).Count)
    Write-Host "  infor visual : $visualServer  addresses: $($visualAddresses -join ', ')  port: $VisualPort"

    if ($visualReachable) {
        Add-Result 'infor visual' 'PASS' "$visualServer answered on port $VisualPort; refresh runs on this machine"
    }
    else {
        Add-Result 'infor visual' 'WARN' "$visualServer did not answer on port $VisualPort; the service will disable refresh on this machine"
    }
}

# MySQL: the four stores' backups and restores need it. The per-store answer is the service's own - it probes
# each database, because a reachable server with a missing database is not a store that can be backed up.
if (-not $configuration.MySqlConnectionString) {
    Add-Result 'mysql host' 'WARN' 'no MySQL login is configured (no MTM_WAITLIST_DB_CONNECTION_STRING and no saved login); the service disables the cache and every store backup and restore until one is supplied'
}
elseif (Test-TcpEndpoint -HostName $mysqlHost -Port $mysqlPort) {
    Add-Result 'mysql host' 'PASS' "$mysqlHost answered on port $mysqlPort; the service probes each store and disables only the ones it cannot reach"
}
else {
    Add-Result 'mysql host' 'WARN' "$mysqlHost did not answer on port $mysqlPort; the service will disable backup and restore for every store it cannot reach"
}

# ---------------------------------------------------------------------------------------------
# 1b. The pieces the secrets step needs - answered for, or stopped on, before anything is changed
# ---------------------------------------------------------------------------------------------
# This gate sits before step 2 and step 3 on purpose. A run that is going to stop for a missing password must
# not have stopped a working service and deleted a working deployment first, which is how a validation failure
# in step 6 once left a machine with no service at all.
if (-not $SkipSecrets -and $script:missingConfiguration.Count -gt 0) {
    Write-Host ''
    Write-Host '--- 1b. configuration still missing ---' -ForegroundColor Cyan
    Add-Result 'secrets source' 'WARN' ('still absent: ' + ($script:missingConfiguration -join ', '))

    $proceedWithoutThem = $true
    if (-not $NonInteractive -and $canPrompt) {
        $proceedWithoutThem = Read-GuidedYesNo `
            -Caption 'Missing configuration' `
            -Message ("The secrets step can only set what it was given, so the service would start with the work that needs $($script:missingConfiguration -join ', ') disabled. Continue without them? Answer No to stop here - nothing has been stopped or deleted yet - set them, and run again.") `
            -DefaultYes $false
    }

    if (-not $proceedWithoutThem) {
        Add-Result 'secrets source' 'FAIL' 'stopped before anything was stopped, deleted or set'
        $guidance = @(
            'The run needs the configuration it asked for before it can set the service''s environment variables.',
            '',
            'Nothing has been changed: no service was stopped, no deployment was deleted, no variable was set.',
            '',
            'Run this script again and answer the questions it asks:',
            '',
            '    pwsh -NoProfile -ExecutionPolicy Bypass -File .\deploy\install-mock-service.ps1',
            '',
            'Or set the values for this user first, then run it non-interactively:',
            '',
            '    setx MTM_WAITLIST_DB_CONNECTION_STRING "Server=<host>;Port=3306;Database=mtm_waitlist;User Id=<user>;Password=<password>;"',
            '    setx MTM_MYSQL_PASSWORD "<password>"',
            '    setx INFOR_VISUAL_SQL_SERVER "VISUAL"',
            '    setx INFOR_VISUAL_SQL_DATABASE "MTMFG"',
            '    setx INFOR_VISUAL_SQL_USER "<user>"',
            '    setx INFOR_VISUAL_SQL_PASSWORD "<password>"',
            '',
            'A machine that only mirrors the cache and must hold no credentials at all should be installed with',
            '-SkipSecrets instead; it then reports what it cannot do rather than asking for it.'
        )
        Stop-Deployment ($guidance -join [Environment]::NewLine) 2
    }
}


# ---------------------------------------------------------------------------------------------
# 2. Stop the running service
# ---------------------------------------------------------------------------------------------
Write-Host ''
Write-Host '--- 2. stop the running service ---' -ForegroundColor Cyan

$running = @(Get-Process -Name $processName -ErrorAction SilentlyContinue)
if ($running.Count -eq 0) {
    Add-Result 'stop running service' 'PASS' 'no instance was running'
}
else {
    foreach ($process in $running) { $process | Stop-Process -Force }
    try {
        $running | Wait-Process -Timeout 30 -ErrorAction Stop
    }
    catch {
        # Timed out; the poll below reports the real state. Never fail on the wait alone: a WinUI
        # process can linger briefly after termination, so a single immediate sample is unreliable and
        # reported "1 process survived" while the API port was already free (observed 2026-09-11).
    }

    $leftover = @()
    $stopDeadline = (Get-Date).AddSeconds(15)
    do {
        $leftover = @(Get-Process -Name $processName -ErrorAction SilentlyContinue)
        if ($leftover.Count -eq 0) { break }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $stopDeadline)

    if ($leftover.Count -eq 0) {
        Add-Result 'stop running service' 'PASS' "stopped $($running.Count) process(es): $($running.Id -join ', ')"
    }
    else {
        Add-Result 'stop running service' 'FAIL' "$($leftover.Count) process(es) survived: $($leftover.Id -join ', ')"
    }
}

# The design exits only on an explicit tray Quit, so a forced stop is the only scriptable option.
$listeners = @(Get-NetTCPConnection -State Listen -LocalPort $apiPort -ErrorAction SilentlyContinue)
if ($listeners.Count -gt 0) {
    Add-Result 'release API port' 'WARN' "port $apiPort is still held by pid(s) $((@($listeners.OwningProcess) | Sort-Object -Unique) -join ', ')"
}
else {
    Add-Result 'release API port' 'PASS' "port $apiPort is free"
}

# ---------------------------------------------------------------------------------------------
# 3. Delete the previous deployment
# ---------------------------------------------------------------------------------------------
Write-Host ''
Write-Host '--- 3. delete the previous deployment ---' -ForegroundColor Cyan

if (Test-Path $TargetPath) {
    $existing = @(Get-ChildItem $TargetPath -Recurse -File -ErrorAction SilentlyContinue)
    try {
        Remove-Item $TargetPath -Recurse -Force -ErrorAction Stop
        Add-Result 'delete previous deployment' 'PASS' "removed $($existing.Count) file(s) from $TargetPath"
    }
    catch {
        Add-Result 'delete previous deployment' 'FAIL' $_.Exception.Message
    }
}
else {
    Add-Result 'delete previous deployment' 'PASS' 'nothing was deployed at that path'
}

if ($PurgeState) {
    if (Test-Path $stateRoot) {
        Remove-Item $stateRoot -Recurse -Force
        Add-Result 'purge service state' 'WARN' "deleted $stateRoot (configuration, backups, run records)"
    }
    else {
        Add-Result 'purge service state' 'PASS' 'no state folder existed'
    }
}
else {
    Add-Result 'keep service state' 'PASS' "state kept at $stateRoot"
}

# ---------------------------------------------------------------------------------------------
# 3b. Upgrade step (T156): drop retired shared-credential material
# ---------------------------------------------------------------------------------------------
# T147 retired the shared API credential, but an install that ran a pre-T147 build still carries the DPAPI
# blob it wrote. The service strips it on load; this also cleans the file — and any backup copy of it — for
# an install that is never re-saved, so the secret cannot outlive the feature that owned it.
if (-not $PurgeState) {
    $configName = 'service-configuration.json'
    $retiredNames = @('CredentialProtected', 'CredentialCreatedUtc', 'Credential')
    $scrubbed = @()

    $candidates = @()
    if (Test-Path $stateRoot) {
        $candidates = @(Get-ChildItem -Path $stateRoot -Recurse -File -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -like "$configName*" })
    }

    foreach ($candidate in $candidates) {
        $json = $null
        try {
            $json = Get-Content -LiteralPath $candidate.FullName -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
        }
        catch {
            # Unparseable: leave it alone. The service's own load path also declines to rewrite a file it
            # cannot read, so malformed content stays visible as the clue it is.
            continue
        }

        if ($null -eq $json -or $null -eq $json.Api) { continue }

        $hit = $false
        foreach ($name in $retiredNames) {
            $property = $json.Api.PSObject.Properties | Where-Object { $_.Name -eq $name }
            if ($property) {
                $json.Api.PSObject.Properties.Remove($property.Name)
                $hit = $true
            }
        }

        if ($hit) {
            [System.IO.File]::WriteAllText($candidate.FullName, ($json | ConvertTo-Json -Depth 12))
            $scrubbed += $candidate.Name
        }
    }

    if ($scrubbed.Count -gt 0) {
        Add-Result 'purge retired credential' 'PASS' ("removed from: " + ($scrubbed -join ', '))
    }
    else {
        Add-Result 'purge retired credential' 'PASS' 'no retired credential material found'
    }
}

# ---------------------------------------------------------------------------------------------
# 3c. Persist the non-secret host details the operator supplied
# ---------------------------------------------------------------------------------------------
# The service resolves its connections from the environment first, so this file is not what makes them work.
# It is what keeps the tray Settings page from showing `localhost` after the deployment pointed the service
# somewhere else. The file is read-modify-written so every setting changed in the UI survives, and no password
# is written here: it reaches the service through MTM_MYSQL_PASSWORD and reaches mysqldump through an option
# file the engine generates (FR-026).
function Set-ServiceSetting {
    param([string[]] $Path, $Value)

    if ($null -eq $script:serviceSettings) { $script:serviceSettings = [pscustomobject]@{} }

    $current = $script:serviceSettings
    for ($index = 0; $index -lt $Path.Length - 1; $index++) {
        $name = $Path[$index]
        $property = $current.PSObject.Properties[$name]
        if ($null -eq $property -or $null -eq $property.Value) {
            $current | Add-Member -NotePropertyName $name -NotePropertyValue ([pscustomobject]@{}) -Force
        }
        $current = $current.PSObject.Properties[$name].Value
    }

    $leaf = $Path[-1]
    if ($current.PSObject.Properties[$leaf]) {
        $current.PSObject.Properties[$leaf].Value = $Value
    }
    else {
        $current | Add-Member -NotePropertyName $leaf -NotePropertyValue $Value
    }
}

$script:serviceSettings = $null
$settingsReadable = $true
if (Test-Path $serviceConfigurationPath) {
    try {
        $script:serviceSettings = Get-Content $serviceConfigurationPath -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
    }
    catch {
        # Unparseable content is evidence, not a blank slate: overwriting it would destroy the clue that
        # explains why the service fell back to its defaults. 3b treats the same file the same way.
        $settingsReadable = $false
    }
}

$settingsWritten = @()
if (-not $settingsReadable) {
    Add-Result 'service settings host details' 'SKIP' 'the existing configuration could not be parsed, so it was left untouched'
}
else {
    try {
    if (-not [string]::IsNullOrWhiteSpace($configuration.MySqlServer)) {
        Set-ServiceSetting -Path @('MySqlConnection', 'Server') -Value $configuration.MySqlServer
        Set-ServiceSetting -Path @('MySqlConnection', 'Port') -Value $configuration.MySqlPort
        if (-not [string]::IsNullOrWhiteSpace($configuration.MySqlUser)) {
            Set-ServiceSetting -Path @('MySqlConnection', 'UserId') -Value $configuration.MySqlUser
        }
        $settingsWritten += 'MySqlConnection'
    }

    if (-not [string]::IsNullOrWhiteSpace($configuration.VisualServer)) {
        Set-ServiceSetting -Path @('VisualSource', 'Server') -Value $configuration.VisualServer
        if (-not [string]::IsNullOrWhiteSpace($configuration.VisualDatabase)) {
            Set-ServiceSetting -Path @('VisualSource', 'Database') -Value $configuration.VisualDatabase
        }
        if (-not [string]::IsNullOrWhiteSpace($configuration.VisualUser)) {
            Set-ServiceSetting -Path @('VisualSource', 'UserId') -Value $configuration.VisualUser
        }
        $settingsWritten += 'VisualSource'
    }

    Set-ServiceSetting -Path @('Api', 'BindAddress') -Value $configuration.ApiBindAddress
    Set-ServiceSetting -Path @('Api', 'Port') -Value $configuration.ApiPort
    $settingsWritten += 'Api'

    if ($script:serviceSettings) {
        New-Item -ItemType Directory -Path $stateRoot -Force | Out-Null
        $temporarySettingsPath = "$serviceConfigurationPath.tmp"
        [System.IO.File]::WriteAllText($temporarySettingsPath, ($script:serviceSettings | ConvertTo-Json -Depth 12))
        Move-Item -LiteralPath $temporarySettingsPath -Destination $serviceConfigurationPath -Force

        Add-Result 'service settings host details' 'PASS' ("updated " + (($settingsWritten | Select-Object -Unique) -join ', ') + " (no password is written)")
    }
    else {
        Add-Result 'service settings host details' 'SKIP' 'the configuration could not be read, so it was left to the service to rewrite'
    }
    }
    catch {
        Add-Result 'service settings host details' 'WARN' "the settings file could not be updated: $($_.Exception.Message)"
    }
}

# ---------------------------------------------------------------------------------------------
# 4. Publish and copy
# ---------------------------------------------------------------------------------------------
Write-Host ''
Write-Host '--- 4. publish and deploy ---' -ForegroundColor Cyan

if ($Publish) {
    $publishOutput = & dotnet publish $projectPath -c Release -p:Platform=x64 -p:PublishProfile=win-x64-selfcontained /m:1 /nodeReuse:false 2>&1
    $publishExit = $LASTEXITCODE
    $profileWarning = $publishOutput | Select-String -Pattern 'NETSDK1198'
    if ($publishExit -ne 0) {
        Add-Result 'publish' 'FAIL' "dotnet publish exited $publishExit"
        $publishOutput | Select-Object -Last 15 | ForEach-Object { Write-Host "      $_" }
    }
    elseif ($profileWarning) {
        Add-Result 'publish' 'FAIL' 'publish profile win-x64-selfcontained was not applied (NETSDK1198) - the build would not be self-contained'
    }
    else {
        Add-Result 'publish' 'PASS' "dotnet publish (Release, win-x64-selfcontained) with no warnings"
    }
}
else {
    # Reusing the output is the fast path; a STALE output is not, and saying so here keeps the failure out of
    # step 5, where it would read as a deployment problem rather than an un-built change.
    if (Test-PublishOutputStale -OutputPath $SourcePath) {
        Add-Result 'publish' 'WARN' 'reusing an existing publish output that is missing content or older than the project - re-run with -Publish to rebuild it'
    }
    else {
        Add-Result 'publish' 'SKIP' 'reusing the existing publish output (-Publish not given)'
    }
}

if (-not (Test-Path (Join-Path $SourcePath $serviceExeName))) {
    Stop-Deployment "No publish output at $SourcePath. Run again with -Publish, or pass -SourcePath." 3
}

New-Item -ItemType Directory -Path $TargetPath -Force | Out-Null
Copy-Item -Path (Join-Path $SourcePath '*') -Destination $TargetPath -Recurse -Force
Add-Result 'copy to install folder' 'PASS' "copied to $TargetPath"

# ---------------------------------------------------------------------------------------------
# 5. Verify the deployment
# ---------------------------------------------------------------------------------------------
Write-Host ''
Write-Host '--- 5. verify the deployment ---' -ForegroundColor Cyan

$sourceFiles = @(Get-ChildItem $SourcePath -Recurse -File)
$targetFiles = @(Get-ChildItem $TargetPath -Recurse -File)
if ($sourceFiles.Count -eq $targetFiles.Count) {
    Add-Result 'file count matches source' 'PASS' "$($targetFiles.Count) files"
}
else {
    Add-Result 'file count matches source' 'FAIL' "source $($sourceFiles.Count) vs target $($targetFiles.Count)"
}

# Every queued read script the publish output ships must reach the install folder. The list is read from the
# output rather than written out here, because a written list has to be extended for every shape and the sixth
# shape (employee_by_number, under its own Module_Startup folder) was left out of it: the deployment validated
# and the service then had no script for that read. A folder that ships nothing is reported rather than passing
# quietly.
$queuesPath = Join-Path $SourcePath 'Database\InforVisual\Queues'
$queuedReadScripts = @(
    Get-ChildItem $queuesPath -Recurse -File -Filter '*.sql' -ErrorAction SilentlyContinue |
        ForEach-Object { $_.FullName.Substring($SourcePath.Length).TrimStart('\') }
)

$required = @(
    $serviceExeName,
    $controlScriptName,
    'assets\mock-service.ico',
    $statusIconRelativePath,
    'Database\Mock.Service\Restore',
    'Microsoft.WindowsAppRuntime.dll'
) + $queuedReadScripts

if ($queuedReadScripts.Count -eq 0) {
    Add-Result 'queued read scripts in the publish output' 'FAIL' "no read scripts under $queuesPath - re-run with -Publish"
}
$missing = @($required | Where-Object { -not (Test-Path (Join-Path $TargetPath $_)) })
if ($missing.Count -eq 0) {
    Add-Result 'required content present' 'PASS' "$($required.Count) required paths (scripts, tray icon, restore artifacts)"
}
else {
    Add-Result 'required content present' 'FAIL' "missing: $($missing -join ', ') - the publish output is probably stale; re-run with -Publish"
}

# Self-contained: the host must not need a .NET or Windows App SDK runtime installed.
$runtimeMarkers = @('System.Private.CoreLib.dll', 'hostfxr.dll', 'coreclr.dll')
$missingRuntime = @($runtimeMarkers | Where-Object { -not (Test-Path (Join-Path $TargetPath $_)) })
$runtimeConfig = Join-Path $TargetPath 'MTM_Waitlist.Mock.Service.runtimeconfig.json'
$includedFrameworks = $false
if (Test-Path $runtimeConfig) {
    $includedFrameworks = [bool]((Get-Content $runtimeConfig -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks)
}
if ($missingRuntime.Count -eq 0 -and $includedFrameworks) {
    Add-Result 'self-contained runtime' 'PASS' "$($runtimeMarkers.Count) runtime markers present; runtimeconfig uses includedFrameworks"
}
else {
    Add-Result 'self-contained runtime' 'FAIL' "missing: $($missingRuntime -join ', '); includedFrameworks=$includedFrameworks"
}

# The corrected work-order addressing guard (T144) must be in the deployed population reads.
$lookupPop = Join-Path $TargetPath 'Database\InforVisual\Queues\Module_Mock\Populations\work_order_lookup_population.sql'
$popText = Get-Content $lookupPop -Raw
if ($popText -match 'SUBSTRING\(LTRIM\(RTRIM\(wo\.BASE_ID\)\), 4, 6\) NOT LIKE' -and $popText -notmatch "RIGHT\('000000'") {
    Add-Result 'population reads current' 'PASS' 'deployed population reads carry the corrected addressable-key guard'
}
else {
    Add-Result 'population reads current' 'FAIL' 'deployed work_order_lookup population does not carry the corrected guard'
}

# ---------------------------------------------------------------------------------------------
# 6. Secrets
# ---------------------------------------------------------------------------------------------
Write-Host ''
Write-Host '--- 6. secrets ---' -ForegroundColor Cyan

if ($SkipSecrets) {
    Add-Result 'secrets' 'SKIP' '-SkipSecrets given'
}
else {
    $configuration = $script:configuration
    $userEnvironmentKey = 'HKCU:\Environment'

    # Only values that were resolved or answered are set. Nothing is invented here, and a variable that is
    # already correct is left alone so a redeploy does not churn the machine's environment.
    $desired = [ordered]@{}
    if (-not [string]::IsNullOrWhiteSpace($configuration.MySqlConnectionString)) {
        $desired['MTM_WAITLIST_DB_CONNECTION_STRING'] = $configuration.MySqlConnectionString
    }
    if (-not [string]::IsNullOrEmpty($configuration.MySqlPassword)) {
        $desired['MTM_MYSQL_PASSWORD'] = $configuration.MySqlPassword
    }
    if (-not [string]::IsNullOrWhiteSpace($configuration.VisualServer)) {
        $desired['INFOR_VISUAL_SQL_SERVER'] = $configuration.VisualServer
    }
    if (-not [string]::IsNullOrWhiteSpace($configuration.VisualDatabase)) {
        $desired['INFOR_VISUAL_SQL_DATABASE'] = $configuration.VisualDatabase
    }
    if (-not [string]::IsNullOrWhiteSpace($configuration.VisualUser)) {
        $desired['INFOR_VISUAL_SQL_USER'] = $configuration.VisualUser
    }
    if (-not [string]::IsNullOrEmpty($configuration.VisualPassword)) {
        $desired['INFOR_VISUAL_SQL_PASSWORD'] = $configuration.VisualPassword
    }

    $unresolved = @()
    if (-not $configuration.MySqlConnectionString) {
        $unresolved += 'MySQL host and login (MTM_WAITLIST_DB_CONNECTION_STRING, MTM_MYSQL_PASSWORD)'
    }
    if (-not $configuration.VisualUser -or -not $configuration.VisualPassword) {
        $unresolved += 'Infor Visual login (INFOR_VISUAL_SQL_USER, INFOR_VISUAL_SQL_PASSWORD)'
    }
    if ($unresolved.Count -gt 0) {
        Add-Result 'unresolved configuration' 'WARN' (($unresolved -join '; ') + ' - answer the prompt or set the variable; the service disables the work it cannot do')
    }

    if ($desired.Count -eq 0) {
        Add-Result 'secrets' 'WARN' 'nothing is configured, so nothing was set - the service starts mirror-only until a host is supplied'
    }
    else {
        $persisted = Get-ItemProperty $userEnvironmentKey -ErrorAction SilentlyContinue
        $changed = [System.Collections.Generic.List[string]]::new()
        foreach ($name in $desired.Keys) {
            # Property access on a key that does not exist yields $null, and under Set-StrictMode that is an error
            # rather than a null - which is how a first run on a machine with no secrets set used to abort here.
            $existing = if ($persisted) { $persisted.PSObject.Properties[$name] } else { $null }
            $current = if ($existing) { $existing.Value } else { $null }

            if ($current -ne $desired[$name]) {
                [Environment]::SetEnvironmentVariable($name, $desired[$name], 'User')
                $changed.Add($name)
            }
        }
        if ($changed.Count -gt 0) {
            Add-Result 'install secrets' 'PASS' "set at User scope: $($changed -join ', ')"
        }
        else {
            Add-Result 'install secrets' 'PASS' "all $($desired.Count) were already set to the expected values"
        }

        # Read back from HKCU\Environment: what a freshly started service will actually inherit.
        $persisted = Get-ItemProperty $userEnvironmentKey -ErrorAction SilentlyContinue
        $bad = @()
        foreach ($name in $desired.Keys) {
            $existing = if ($persisted) { $persisted.PSObject.Properties[$name] } else { $null }
            $value = if ($existing) { $existing.Value } else { $null }
            if (-not $value -or $value -ne $desired[$name]) { $bad += $name }
        }
        if ($bad.Count -eq 0) {
            Add-Result 'secrets persisted' 'PASS' "all $($desired.Count) read back from HKCU\Environment and match"
        }
        else {
            Add-Result 'secrets persisted' 'FAIL' "mismatched or empty: $($bad -join ', ')"
        }

        # Applying them to THIS process is what makes the started service receive them. Writing a User-scope
        # variable does not update any existing environment block, and Start-Process hands the child a copy of
        # this process's block - so without this the service starts with no credentials and every read fails
        # with "Access denied for user ''@'localhost' (using password: NO)". Learned the hard way, 2026-09-11.
        foreach ($name in $desired.Keys) {
            [Environment]::SetEnvironmentVariable($name, $desired[$name], 'Process')
        }
        $notInProcess = @($desired.Keys | Where-Object {
                [Environment]::GetEnvironmentVariable($_, 'Process') -ne $desired[$_]
            })
        if ($notInProcess.Count -eq 0) {
            Add-Result 'secrets inherited by child' 'PASS' "this process now carries all $($desired.Count), so the service it starts inherits them"
        }
        else {
            Add-Result 'secrets inherited by child' 'FAIL' "not present in this process: $($notInProcess -join ', ')"
        }
    }

    # Prove they work: the service never runs on a config it cannot connect with.
    #
    # The check needs the driver assemblies, not a solution build. The publish output and the deployed folder both
    # carry them, so a machine that has never been built here can still prove its credentials - and the message
    # names every place that was tried instead of asking for a build that may not have been the intent.
    $clientBinCandidates = @(
        (Join-Path $repoRoot 'bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64'),
        $SourcePath,
        $TargetPath
    )
    $clientBin = $clientBinCandidates |
        Where-Object { $_ -and (Test-Path (Join-Path $_ 'MySqlConnector.dll')) } |
        Select-Object -First 1

    $visualConfigured = (-not [string]::IsNullOrWhiteSpace($configuration.VisualServer)) -and
        (-not [string]::IsNullOrWhiteSpace($configuration.VisualUser)) -and
        (-not [string]::IsNullOrEmpty($configuration.VisualPassword))

    # Windows PowerShell 5.1 runs on .NET Framework and cannot load a .NET 10 driver at all: LoadFrom succeeds,
    # then every type in it stays unresolvable and the first use throws "Unable to find type". Proving it here,
    # once, turns that into a plain SKIP rather than a crash halfway through the deployment (seen on the cache
    # host, 2026-11-30). PowerShell 7 loads the same file from the same folder without trouble.
    $driverUsable = $true
    $driverProblem = $null
    if ($clientBin) {
        try {
            [void][System.Reflection.Assembly]::LoadFrom((Join-Path $clientBin 'MySqlConnector.dll'))
            $null = [MySqlConnector.MySqlConnectionStringBuilder]::new('Server=probe;')
        }
        catch {
            $driverUsable = $false
            $driverProblem = $_.Exception.Message.Split([Environment]::NewLine)[0]
        }
    }

    if (-not $clientBin) {
        Add-Result 'connection proofs' 'SKIP' ("the driver assemblies were not found in " + (($clientBinCandidates | Where-Object { $_ }) -join ', ') + '; publish the service, then run this again')
    }
    elseif (-not $configuration.MySqlConnectionString -and -not $visualConfigured) {
        Add-Result 'connection proofs' 'SKIP' 'nothing is configured, so there is nothing to prove'
    }
    elseif (-not $driverUsable) {
        Add-Result 'connection proofs' 'SKIP' ("this shell cannot load the .NET driver from $clientBin ($($PSVersionTable.PSEdition) $($PSVersionTable.PSVersion)): $driverProblem. Run the deployment from PowerShell 7 - pwsh -NoProfile -ExecutionPolicy Bypass -File .\deploy\install-mock-service.ps1 - and the credentials are then proved by connecting.")
    }
    else {
        # The Visual proof needs the SQL client too, and a candidate folder may carry only the MySQL driver.
        $sqlClientPath = Join-Path $clientBin 'Microsoft.Data.SqlClient.dll'
        $sqlClientLoaded = Test-Path $sqlClientPath
        if ($sqlClientLoaded) { [void][System.Reflection.Assembly]::LoadFrom($sqlClientPath) }

        if (-not $configuration.MySqlConnectionString) {
            Add-Result 'MySQL connections' 'WARN' 'no MySQL connection is configured, so it could not be proved from here'
        }
        else {
            # Which server these credentials are proved against.
            #
            # The resolved value names the configured host. A machine that cannot reach it has NOT been given
            # wrong credentials, and the service falls back to this machine's own MySQL - so the proof follows
            # the same rule: the configured host when it answers, otherwise this machine's server when that
            # answers, otherwise the credentials cannot be proved from here and it is reported as such.
            # Only a proof that actually ran can FAIL.
            $waitlistBuilder = [MySqlConnector.MySqlConnectionStringBuilder]::new($configuration.MySqlConnectionString)
            $configuredHost = $waitlistBuilder.Server
            $configuredPort = if ($waitlistBuilder.Port -gt 0) { [int]$waitlistBuilder.Port } else { 3306 }

            $proofHost = $configuredHost
            $proofSubstitution = $null

            if (-not (Test-TcpEndpoint -HostName $configuredHost -Port $configuredPort)) {
                if (Test-TcpEndpoint -HostName 'localhost' -Port $configuredPort) {
                    $proofHost = 'localhost'
                    $proofSubstitution = "$configuredHost did not answer, so the credentials were proved against this machine's MySQL, which is what the service falls back to here"
                }
                else {
                    $proofHost = $null
                }
            }

            if (-not $proofHost) {
                Add-Result 'MySQL connections' 'WARN' "neither $configuredHost nor this machine's MySQL answered, so the credentials could not be proved from here; the service disables the MySQL work it cannot do"
            }
            else {
                $dbFailures = @()
                foreach ($database in @('mtm_mock', 'mtm_waitlist', 'mtm_wip_application_winforms', 'mtm_receiving_application')) {
                    $builder = [MySqlConnector.MySqlConnectionStringBuilder]::new($configuration.MySqlConnectionString)
                    $builder.Database = $database
                    $builder.Server = $proofHost
                    try {
                        $connection = [MySqlConnector.MySqlConnection]::new($builder.ConnectionString)
                        $connection.Open(); $connection.Dispose()
                    }
                    catch { $dbFailures += "$database ($($_.Exception.Message))" }
                }
                if ($dbFailures.Count -eq 0) {
                    $detail = 'mtm_mock, mtm_waitlist, mtm_wip_application_winforms, mtm_receiving_application'
                    if ($proofSubstitution) { $detail = "$detail - $proofSubstitution" }
                    Add-Result 'MySQL connections' 'PASS' $detail
                }
                else {
                    # A reachable server that refused these credentials is a real failure: no fallback can hide a
                    # wrong password, and the service would fail the same way.
                    Add-Result 'MySQL connections' 'FAIL' ($dbFailures -join '; ')
                }
            }
        }

        if (-not $visualConfigured) {
            # Nothing to prove and no local stand-in exists, so this is reported, not failed. Refresh needs
            # Infor Visual and the service will disable it on this machine (T167).
            Add-Result 'Infor Visual connection' 'WARN' 'no complete Infor Visual login is configured, so it could not be proved from here; refresh stays disabled on this machine'
        }
        elseif (-not $sqlClientLoaded) {
            Add-Result 'Infor Visual connection' 'WARN' "Microsoft.Data.SqlClient.dll is not in $clientBin, so the Visual login could not be proved from here"
        }
        else {
            $visualAddresses = @(
                try { [System.Net.Dns]::GetHostAddresses($configuration.VisualServer) | Where-Object { $_.AddressFamily -eq 'InterNetwork' } | ForEach-Object { $_.IPAddressToString } }
                catch { @() }
            )
            $visualReachable = [bool](@($visualAddresses | Where-Object { Test-TcpEndpoint -HostName $_ -Port $VisualPort }).Count)

            if (-not $visualReachable) {
                Add-Result 'Infor Visual connection' 'WARN' "$($configuration.VisualServer) did not answer on port $VisualPort, so the login could not be proved from here; the service disables refresh on this machine"
            }
            else {
                $visualBuilder = [Microsoft.Data.SqlClient.SqlConnectionStringBuilder]::new()
                $visualBuilder['Data Source'] = $configuration.VisualServer
                $visualBuilder['Initial Catalog'] = $configuration.VisualDatabase
                $visualBuilder['User ID'] = $configuration.VisualUser
                $visualBuilder['Password'] = $configuration.VisualPassword
                $visualBuilder['TrustServerCertificate'] = $true
                $visualBuilder['Encrypt'] = $false
                $visualBuilder['Connect Timeout'] = 15
                try {
                    $connection = [Microsoft.Data.SqlClient.SqlConnection]::new($visualBuilder.ConnectionString)
                    $connection.Open()
                    $command = $connection.CreateCommand(); $command.CommandText = 'SELECT SUSER_SNAME();'
                    Add-Result 'Infor Visual connection' 'PASS' "login=$($command.ExecuteScalar()) on $($configuration.VisualServer)/$($configuration.VisualDatabase)"
                    $connection.Dispose()
                }
                catch {
                    Add-Result 'Infor Visual connection' 'FAIL' $_.Exception.Message
                }
            }
        }
    }
}

# ---------------------------------------------------------------------------------------------
# 6b. Remote access - the Windows Firewall rule the API needs
# ---------------------------------------------------------------------------------------------
# A caller is authorized by its application user name, not by a secret (T147), so reachability is the whole of
# what a deployment can provide here. The state is always reported; a rule is created only when the prompt was
# answered yes, and an unelevated run prints the command instead of pretending it succeeded.
Write-Host ''
Write-Host '--- 6b. remote access (firewall) ---' -ForegroundColor Cyan

$serviceExePath = Join-Path $TargetPath $serviceExeName
$inboundAllowed = $false
$blockingRules = @()

try {
    $programRules = @(Get-NetFirewallApplicationFilter -Program $serviceExePath -ErrorAction SilentlyContinue |
        Get-NetFirewallRule -ErrorAction SilentlyContinue)

    foreach ($rule in $programRules) {
        if ($rule.Direction -ne 'Inbound' -or -not $rule.Enabled) { continue }
        if ($rule.Action -eq 'Allow') { $inboundAllowed = $true }
        elseif ($rule.Action -eq 'Block') { $blockingRules += $rule.DisplayName }
    }

    if (-not $inboundAllowed) {
        # `LocalPort` is a property of the port filter, not a parameter of the cmdlet: filtering with -LocalPort
        # throws "parameter cannot be found", which turned this whole report into one permanent WARN.
        $portFilters = @(Get-NetFirewallPortFilter -Protocol TCP -ErrorAction SilentlyContinue |
            Where-Object {
                $ports = @($_.LocalPort)
                ($ports -contains "$apiPort") -or ($ports -contains 'Any')
            })
        $portRules = @($portFilters |
            Get-NetFirewallRule -ErrorAction SilentlyContinue |
            Where-Object { $_.Direction -eq 'Inbound' -and $_.Enabled -and $_.Action -eq 'Allow' })
        if ($portRules.Count -gt 0) { $inboundAllowed = $true }
    }
}
catch {
    Add-Result 'firewall state' 'WARN' "the firewall state could not be read: $($_.Exception.Message)"
}

if ($inboundAllowed) {
    Add-Result 'firewall inbound' 'PASS' "an inbound allow rule covers TCP $apiPort, so other computers can call the API"
}
else {
    $detail = "no inbound allow rule covers TCP $apiPort"
    if ($blockingRules.Count -gt 0) { $detail += " (blocking rule(s): $($blockingRules -join ', '))" }
    $ruleCommand = "New-NetFirewallRule -DisplayName 'MTM_Waitlist.Mock.Service API ($apiPort)' -Direction Inbound -Action Allow -Protocol TCP -LocalPort $apiPort -Profile Domain,Private"

    if (-not $script:configuration.AllowFirewall) {
        Add-Result 'firewall inbound' 'WARN' "$detail - the API stays reachable from this machine only; run in an elevated shell: $ruleCommand"
    }
    else {
        $isElevated = $false
        try {
            $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
            $isElevated = ([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
        }
        catch {
            $isElevated = $false
        }

        if (-not $isElevated) {
            Add-Result 'firewall inbound' 'WARN' "$detail - creating the rule needs an elevated run; run as administrator: $ruleCommand"
        }
        else {
            try {
                New-NetFirewallRule -DisplayName "MTM_Waitlist.Mock.Service API ($apiPort)" -Direction Inbound -Action Allow `
                    -Protocol TCP -LocalPort $apiPort -Profile Domain, Private -ErrorAction Stop | Out-Null
                Add-Result 'firewall inbound' 'PASS' "created an inbound allow rule for TCP $apiPort (Domain, Private)"
            }
            catch {
                Add-Result 'firewall inbound' 'WARN' "the allow rule could not be created: $($_.Exception.Message)"
            }
        }
    }
}

if (Test-Failed) {
    Stop-Deployment 'Deployment failed its validation; the service was not started. See the summary above.' 1
}

# ---------------------------------------------------------------------------------------------
# 7. Start and health-check
# ---------------------------------------------------------------------------------------------
Write-Host ''
Write-Host '--- 7. start and health-check ---' -ForegroundColor Cyan

if ($SkipServiceStart) {
    Add-Result 'service start' 'SKIP' '-SkipServiceStart given'
}
else {
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

    $exePath = Join-Path $TargetPath $serviceExeName
    $started = Start-Process $exePath -PassThru
    $deadline = (Get-Date).AddSeconds($HealthCheckTimeoutSeconds)
    $listening = $false
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500
        if (Get-NetTCPConnection -State Listen -LocalPort $apiPort -ErrorAction SilentlyContinue) { $listening = $true; break }
    }

    $process = Get-Process -Name $processName -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($process -and $process.Responding) {
        Add-Result 'service process' 'PASS' "pid=$($process.Id) responding"
    }
    else {
        Add-Result 'service process' 'FAIL' 'the service is not running'
    }

    if ($listening) {
        Add-Result 'API port bound' 'PASS' "$apiPort is listening"
    }
    else {
        Add-Result "API port bound" 'FAIL' "nothing is listening on $apiPort after $HealthCheckTimeoutSeconds s"
    }

    if ($process) {
        # Tray-only: the documented state is no main window at all.
        $windowCondition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $process.Id)
        $windows = [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $windowCondition)
        if ($windows.Count -eq 0 -and $process.MainWindowHandle -eq 0) {
            Add-Result 'tray-only (no window)' 'PASS' 'no top-level window, MainWindowHandle=0'
        }
        else {
            Add-Result 'tray-only (no window)' 'FAIL' "$($windows.Count) top-level window(s) found; MainWindowHandle=$($process.MainWindowHandle)"
        }
    }

    # Authenticated endpoints must refuse a caller that names no operator (T147).
    $statusUrl = "http://localhost:$apiPort/api/status"
    $httpCode = (& curl.exe -s -o NUL -w '%{http_code}' $statusUrl 2>$null)
    if ("$httpCode" -eq '401') {
        Add-Result 'API refuses an unnamed caller' 'PASS' "GET /api/status -> 401"
    }
    else {
        Add-Result 'API refuses an unnamed caller' 'FAIL' "GET /api/status -> '$httpCode' (expected 401)"
    }

    # Single instance: a second launch must redirect and exit.
    $second = Start-Process $exePath -PassThru
    [void]$second.WaitForExit(15000)
    $survivors = @(Get-Process -Name $processName -ErrorAction SilentlyContinue)
    if ($second.HasExited -and $survivors.Count -eq 1) {
        Add-Result 'single instance' 'PASS' 'a second launch redirected and exited'
    }
    else {
        Add-Result 'single instance' 'FAIL' "second copy exited=$($second.HasExited); survivors=$($survivors.Count)"
    }

    # Auto-start is on by default, so the first run registers it pointing at this install folder.
    $runEntry = (Get-ItemProperty $runKeyPath -ErrorAction SilentlyContinue).PSObject.Properties[$runValueName].Value
    if ($runEntry -eq $exePath -or $runEntry -eq "`"$exePath`"") {
        Add-Result 'auto-start registration' 'PASS' 'HKCU Run entry points at this install folder'
    }
    elseif ($runEntry) {
        Add-Result 'auto-start registration' 'WARN' "registered, but points elsewhere: $runEntry"
    }
    else {
        Add-Result 'auto-start registration' 'WARN' 'no HKCU Run entry (expected on a first run with AutoStartAtLogon=true)'
    }
}

# ---------------------------------------------------------------------------------------------
# 8. Desktop shortcut
# ---------------------------------------------------------------------------------------------
Write-Host ''
Write-Host '--- 8. desktop shortcut ---' -ForegroundColor Cyan

if ($SkipDesktopShortcut) {
    Add-Result 'desktop shortcut' 'SKIP' '-SkipDesktopShortcut given'
}
else {
    # The label is read from the app's own resources so the desktop entry and the window title cannot
    # drift apart; the file name has to stay legal, so any path character is folded to a space.
    $appTitle = 'MTM mock cache service'
    $reswPath = Join-Path $repoRoot 'MTM_Waitlist.Mock.Service\Strings\en-us\Resources.resw'
    if (Test-Path $reswPath) {
        $titleEntry = ([xml](Get-Content $reswPath -Raw)).root.data | Where-Object { $_.name -eq 'Service_Shell.Title' }
        if ($titleEntry -and $titleEntry.value) { $appTitle = $titleEntry.value }
    }
    $appTitle = $appTitle -replace '[\\/:*?"<>|]', ' '

    $shortcutName = $appTitle
    $controlScriptPath = Join-Path $TargetPath $controlScriptName

    # The configured path is the operator's desktop. It is absent when the profile's Desktop is
    # redirected (this host redirects jkoll's into OneDrive), and a shortcut written to a path nobody can
    # see is worse than no shortcut, so fall back to the shell's Desktop known folder - which is jkoll's,
    # because this script runs as that account - and report which one was used.
    $desktopSource = $DesktopPath
    $resolvedDesktop = $DesktopPath
    if (-not (Test-Path $resolvedDesktop)) {
        $knownDesktop = [Environment]::GetFolderPath('Desktop')
        if ($knownDesktop -and (Test-Path $knownDesktop)) {
            $resolvedDesktop = $knownDesktop
            $desktopSource = "$DesktopPath is absent; resolved to $knownDesktop"
        }
    }
    $shortcutPath = Join-Path $resolvedDesktop "$shortcutName.lnk"

    # Prefer PowerShell 7 where the host has it, and fall back to Windows PowerShell, which every Windows
    # installation carries. The restart script is written to parse under both, and under neither does it
    # need elevation.
    $powerShellPath = $null
    $pwshCommand = Get-Command pwsh -ErrorAction SilentlyContinue
    if ($pwshCommand) { $powerShellPath = $pwshCommand.Source }
    if (-not $powerShellPath) {
        $powerShellPath = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    }

    if (-not (Test-Path $DesktopPath) -and -not (Test-Path $resolvedDesktop)) {
        Add-Result 'desktop shortcut' 'FAIL' "there is no desktop folder at $DesktopPath"
    }
    elseif (-not (Test-Path $powerShellPath)) {
        Add-Result 'desktop shortcut' 'FAIL' "there is no PowerShell interpreter at $powerShellPath"
    }
    elseif (-not (Test-Path $controlScriptPath)) {
        Add-Result 'desktop shortcut' 'FAIL' "$controlScriptName was not deployed to $TargetPath"
    }
    else {
        $existed = Test-Path $shortcutPath
        $failure = $null
        try {
            # Owner decision: an existing shortcut of this name is REPLACED rather than left alone, so a
            # redeploy after the install folder moves cannot leave a shortcut pointing at nothing.
            if ($existed) { Remove-Item $shortcutPath -Force -ErrorAction Stop }

            $shell = New-Object -ComObject WScript.Shell
            try {
                $shortcut = $shell.CreateShortcut($shortcutPath)
                $shortcut.TargetPath = $powerShellPath
                # No -Action: the shortcut opens the prompt, so the operator picks what happens and can
                # read what each choice does first.
                $shortcut.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$controlScriptPath`""
                $shortcut.WorkingDirectory = $TargetPath
                $shortcut.IconLocation = "$(Join-Path $TargetPath $serviceExeName),0"
                $shortcut.Description = "Show, restart or shut down $appTitle."
                $shortcut.Save()

                # Read the saved file back: a shortcut that silently kept an old target would be worse
                # than no shortcut, because nothing would tell the operator why it did nothing.
                $saved = $shell.CreateShortcut($shortcutPath)
                if (-not (Test-Path $shortcutPath)) { $failure = 'the shortcut was not created' }
                elseif ($saved.TargetPath -ne $powerShellPath) { $failure = "target is '$($saved.TargetPath)'" }
                elseif ($saved.Arguments -notlike "*$controlScriptPath*") { $failure = "arguments are '$($saved.Arguments)'" }
            }
            finally {
                if ($shell) { [void][System.Runtime.InteropServices.Marshal]::ReleaseComObject($shell) }
            }
        }
        catch {
            $failure = $_.Exception.Message
        }

        if ($failure) {
            Add-Result 'desktop shortcut' 'FAIL' "$shortcutPath : $failure"
        }
        elseif ($existed) {
            Add-Result 'desktop shortcut' 'PASS' "replaced $shortcutPath (opens $controlScriptName)"
        }
        else {
            Add-Result 'desktop shortcut' 'PASS' "created $shortcutPath (opens $controlScriptName); $desktopSource"
        }

        # Also attempt the same shortcut on the other operator profile. Best effort by design: this is a
        # convenience for whoever signs in there, so a profile that is not on this machine is skipped and an
        # unwritable folder is a warning — either way the deployment still succeeds.
        if (-not $failure -and $AdditionalDesktopPaths) {
            foreach ($extraDesktop in $AdditionalDesktopPaths) {
                $extraTarget = $extraDesktop

                # Which folder the profile's desktop ACTUALLY is. A redirected Desktop leaves the literal
                # path behind as an empty husk on some machines, so "it exists" is not the answer - the
                # OneDrive-redirected folder is where the shell shows things, and GetFolderPath only answers
                # for the account running this script. The redirected folder therefore wins when it exists.
                $profileRoot = Split-Path -Parent $extraDesktop
                $redirected = @(
                    Get-ChildItem -Path $profileRoot -Directory -Filter 'OneDrive*' -ErrorAction SilentlyContinue |
                        ForEach-Object { Join-Path $_.FullName 'Desktop' } |
                        Where-Object { Test-Path $_ }
                )
                if ($redirected.Count -gt 0) { $extraTarget = $redirected[0] }

                if (-not (Test-Path $extraTarget)) {
                    Add-Result 'desktop shortcut (extra)' 'SKIP' "$extraTarget is not on this machine"
                    continue
                }

                if ($extraTarget -eq $resolvedDesktop) {
                    # The primary desktop already received it; writing it twice would be two rows for one icon.
                    Add-Result 'desktop shortcut (extra)' 'SKIP' "$extraTarget is already covered by the shortcut above"
                    continue
                }

                $extraShortcutPath = Join-Path $extraTarget "$shortcutName.lnk"
                try {
                    if (Test-Path $extraShortcutPath) { Remove-Item $extraShortcutPath -Force -ErrorAction Stop }

                    $extraShell = New-Object -ComObject WScript.Shell
                    try {
                        $extraShortcut = $extraShell.CreateShortcut($extraShortcutPath)
                        $extraShortcut.TargetPath = $powerShellPath
                        $extraShortcut.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$controlScriptPath`""
                        $extraShortcut.WorkingDirectory = $TargetPath
                        $extraShortcut.IconLocation = "$(Join-Path $TargetPath $serviceExeName),0"
                        $extraShortcut.Description = "Show, restart or shut down $appTitle."
                        $extraShortcut.Save()
                    }
                    finally {
                        if ($extraShell) { [void][System.Runtime.InteropServices.Marshal]::ReleaseComObject($extraShell) }
                    }

                    Add-Result 'desktop shortcut (extra)' 'PASS' "created $extraShortcutPath (opens $controlScriptName)"
                }
                catch {
                    Add-Result 'desktop shortcut (extra)' 'WARN' "$extraShortcutPath : $($_.Exception.Message)"
                }
            }
        }
    }
}

# ---------------------------------------------------------------------------------------------
# Summary
# ---------------------------------------------------------------------------------------------
Write-Host ''
Write-Host '=== SUMMARY ===' -ForegroundColor Cyan
$script:results | Format-Table -AutoSize | Out-String -Width 200 | Write-Host

$failed = @($script:results | Where-Object { $_.Status -eq 'FAIL' })
$warned = @($script:results | Where-Object { $_.Status -eq 'WARN' })
if ($failed.Count -eq 0) {
    Write-Host "DEPLOYMENT OK - $($script:results.Count) checks, $($warned.Count) warning(s)." -ForegroundColor Green
    Write-Host "Install folder : $TargetPath"
    Write-Host "Service state  : $stateRoot"
    Write-Host ''
    Wait-GuidedClose
    exit 0
}
Write-Host "DEPLOYMENT FAILED - $($failed.Count) check(s) failed." -ForegroundColor Red
Write-Host ''
Wait-GuidedClose
exit 1
