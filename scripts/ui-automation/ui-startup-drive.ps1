# Drive MTM_Waitlist through its whole startup flow: launch, first-run connection, machine setup, sign-in,
# and the hand-over to the shell. One invocation, one outcome.
#
# WHY THIS SHAPE
#   ui-drive.ps1 does one deliberate action per call, which is right for exploring a signed-in page and wrong for
#   the launch: the launch chooses its own stage (connection setup, machine setup, sign-in, a stated stop, or the
#   shell), and a person does not choose it either. This script waits for whichever stage the pipeline picks,
#   completes it with the facts it was given, and carries on until the shell is up or the launch states a stop.
#
#   The stage is recognised by the startup module's own automation ids, across every window the app owns: the
#   splash, connection setup, machine setup, sign-in, a blocked state and the shell are separate windows.
#
# CREDENTIALS
#   The PIN is passed in, never defaulted, for the same reason ui-drive.ps1 does not default it: this file is
#   committed, and a working PIN in source is a credential in source. -Pin falls back to MTM_WAITLIST_DEV_PIN in
#   the caller's environment; the account falls back to MTM_WAITLIST_DEV_USER and then to this machine's own user.
#
# USAGE
#   $env:MTM_WAITLIST_DEV_PIN = '<pin>'
#   pwsh -File scripts/ui-automation/ui-startup-drive.ps1 -Identifier TEST.ADMIN
#   pwsh -File scripts/ui-automation/ui-startup-drive.ps1 -Identifier TEST.ADMIN -Pin <pin> -Restart
#   pwsh -File scripts/ui-automation/ui-startup-drive.ps1 -Identifier TEST.ADMIN -Pin <pin> -NewPin <pin> -Restart
#
# EXIT CODES
#   0  the shell is up
#   1  the launch stated a stop, or a stage could not be completed; the reason is printed
#   2  a required argument is missing

[CmdletBinding()]
param(
    [string]$Identifier = $(if ($env:MTM_WAITLIST_DEV_USER) { $env:MTM_WAITLIST_DEV_USER } else { $env:USERNAME }),

    [string]$Pin = $env:MTM_WAITLIST_DEV_PIN,

    # The PIN to choose when the account is on a temporary credential and the store asks for a new one.
    [string]$NewPin,

    # Kill a running instance first, so the whole flow is exercised from a cold start.
    [switch]$Restart,

    # For the first-run connection surface: MySQL details. Taken from the environment when omitted.
    [string]$MySqlServer,
    [int]$MySqlPort = 0,
    [string]$MySqlUser,
    [string]$MySqlPassword = $env:MTM_MYSQL_PASSWORD,

    # For the machine-setup surface, when this computer is not registered.
    [string]$Location = 'Home PC',
    [string]$Building = '',

    # Click Try again once when the launch stops, then keep waiting for the next stage.
    [switch]$RetryStops,

    [string]$EvidenceDir = "$env:TEMP\startup-drive",
    [string]$Exe = '',
    [int]$WaitSeconds = 90,
    [switch]$NoEvidence
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\uia-common.ps1"

if ([string]::IsNullOrWhiteSpace($Pin)) {
    Write-Host 'A PIN is required: set MTM_WAITLIST_DEV_PIN or pass -Pin.' -ForegroundColor Red
    exit 2
}

# $PSScriptRoot is not populated when it is used as a parameter default in this host, so the executable is
# resolved here rather than in the param block - the same reason ui-drive.ps1 and uia-surface-walk.ps1 do it here.
if ([string]::IsNullOrWhiteSpace($Exe)) {
    $Exe = [System.IO.Path]::GetFullPath((Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64\MTM_Waitlist.exe'))
}

$MtmWaitSeconds = $WaitSeconds

# The short names ui-drive.ps1 uses for the shared enumerations.
$CT = $UiaCT
$Scope = $UiaScope

$stageIds = [ordered]@{
    shell        = 'ShellPage_Navigation'
    blocked      = 'BlockedStateWindow_Root'
    connection   = 'ConnectionSetupWindow_Root'
    machinesetup = 'MachineSetupWindow_Root'
    signin       = 'SignInWindow_Root'
}

New-Item -ItemType Directory -Force -Path $EvidenceDir | Out-Null

function Write-StartupEvidence {
    param([string]$Label, [string]$Note = '')

    if ($NoEvidence) { return }

    $windows = @(Get-MtmAppWindows)
    if ($windows.Count -eq 0) { return }

    $root = $windows[0]
    $path = Join-Path $EvidenceDir ("{0}.txt" -f $Label)
    $all = @($root.FindAll($Scope::Descendants, $UiaAny))
    $texts = @($all | Where-Object { $_.Current.ControlType -eq $CT::Text -and $_.Current.Name } | ForEach-Object { $_.Current.Name })
    $buttons = @($all | Where-Object { $_.Current.ControlType -eq $CT::Button -and $_.Current.Name } | ForEach-Object { $_.Current.Name })
    $edits = @($all | Where-Object { $_.Current.ControlType -eq $CT::Edit } | ForEach-Object {
            if ($_.Current.IsPassword) { '●●●●' } else { $_.Current.Name }
        })

    @(
        "# $Label"
        "when   : $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
        "window : '$($root.Current.Name)'  hwnd=$($root.Current.NativeWindowHandle)"
        if ($Note) { "note   : $Note" }
        ''
        "## Buttons ($($buttons.Count))"
        $buttons
        ''
        "## Edits ($($edits.Count))"
        $edits
        ''
        "## Texts ($($texts.Count))"
        $texts
    ) | Set-Content -Path $path -Encoding utf8

    Write-Host "evidence  : $path" -ForegroundColor DarkGray
}

function Find-VisibleById {
    param([string]$Id)

    foreach ($window in Get-MtmAppWindows) {
        $element = Find-MtmById -Root $window -Id $Id
        if ($element -and -not $element.Current.IsOffscreen) { return $element }
    }
    return $null
}

function Wait-StartupStage {
    param([int]$TimeoutSeconds = 0, [string[]]$Exclude = @())

    if ($TimeoutSeconds -le 0) { $TimeoutSeconds = $MtmWaitSeconds }

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        foreach ($window in Get-MtmAppWindows) {
            foreach ($stage in $stageIds.Keys) {
                if ($Exclude -contains $stage) { continue }
                if (Find-MtmById -Root $window -Id $stageIds[$stage]) { return $stage }
            }
        }
        Start-Sleep -Milliseconds $MtmPollMilliseconds
    }

    $titles = @(Get-MtmAppWindows | ForEach-Object { $_.Current.Name })
    throw "No startup stage appeared within $TimeoutSeconds s. Windows: $($titles -join ' | ')"
}

function Wait-VisibleById {
    param([string]$Id, [string]$What = 'control', [int]$TimeoutSeconds = 10)

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $element = Find-VisibleById -Id $Id
        if ($element) { return $element }
        Start-Sleep -Milliseconds $MtmPollMilliseconds
    }
    return $null
}

function Wait-AnyStageChange {
    param([string]$CurrentStage, [int]$TimeoutSeconds = 0)

    if ($TimeoutSeconds -le 0) { $TimeoutSeconds = $MtmWaitSeconds }

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        foreach ($window in Get-MtmAppWindows) {
            foreach ($stage in $stageIds.Keys) {
                if ($stage -eq $CurrentStage) { continue }
                if (Find-MtmById -Root $window -Id $stageIds[$stage]) { return $stage }
            }
        }
        Start-Sleep -Milliseconds $MtmPollMilliseconds
    }
    return $null
}

function Read-TextById {
    param([string]$Id)

    foreach ($window in Get-MtmAppWindows) {
        $element = Find-MtmById -Root $window -Id $Id
        if ($element) { return $element.Current.Name }
    }
    return ''
}

function Stop-WithReason {
    param([string]$Reason)

    Write-Host ''
    Write-Host "STOPPED  : $Reason" -ForegroundColor Red
    exit 1
}

# Resolves the MySQL details the first-run connection surface asks for, from the arguments or from the environment
# the same way the application resolves them. Nothing is printed.
if (-not $MySqlServer -or -not $MySqlUser -or [string]::IsNullOrEmpty($MySqlPassword)) {
    $connectionString = $env:MTM_WAITLIST_DB_CONNECTION_STRING
    if (-not $connectionString) { $connectionString = $env:MTM_WAITLIST_STARTUP_DB_CONNECTION_STRING }

    if ($connectionString) {
        $builder = [System.Data.Common.DbConnectionStringBuilder]::new()
        $builder.ConnectionString = $connectionString

        if (-not $MySqlServer) { $MySqlServer = [string]$builder['Server'] }
        if ($MySqlPort -le 0) {
            $MySqlPort = if ($builder.ContainsKey('Port')) { [int]$builder['Port'] } else { 3306 }
        }
        if (-not $MySqlUser) { $MySqlUser = [string]$builder['User Id'] }
        if ([string]::IsNullOrEmpty($MySqlPassword) -and $builder.ContainsKey('Password')) {
            $MySqlPassword = [string]$builder['Password']
        }
    }
}

if ($Restart) {
    [void](Stop-MtmApp)
    Write-Host 'restart   : stopped any running instance' -ForegroundColor DarkGray
}

if (-not (Get-MtmAppProcess)) {
    if (-not (Test-Path $Exe)) { throw "Executable not found: $Exe" }

    # The application resolves its store from these variables when its own appsettings.json names none.
    $connectionString = $env:MTM_WAITLIST_DB_CONNECTION_STRING
    if ($connectionString) {
        $env:MTM_WAITLIST_STARTUP_DB_CONNECTION_STRING = $connectionString
        Write-Host 'store     : from MTM_WAITLIST_DB_CONNECTION_STRING' -ForegroundColor DarkGray
    }

    Start-Process -FilePath $Exe | Out-Null
    Write-Host "launched  : $Exe" -ForegroundColor Green
}
else {
    Write-Host 'launched  : already running' -ForegroundColor DarkGray
}

$stopRetried = $false

while ($true) {
    $stage = Wait-StartupStage
    Write-Host "stage     : $stage" -ForegroundColor Green
    Write-StartupEvidence -Label ("{0:HHmmss}-{1}" -f (Get-Date), $stage) -Note 'startup stage'

    switch ($stage) {
        'shell' {
            Write-Host 'shell     : the main screens are up' -ForegroundColor Green
            exit 0
        }

        'blocked' {
            $reason = Read-TextById -Id 'BlockedStateWindow_Diagnosis'
            Write-StartupEvidence -Label ("{0:HHmmss}-blocked" -f (Get-Date)) -Note $reason

            if ($RetryStops -and -not $stopRetried) {
                $stopRetried = $true
                $retry = Wait-MtmById -Id 'BlockedStateWindow_RetryButton' -What 'Try again button'
                Invoke-MtmElement -Element $retry -What 'Try again'
                Write-Host "retried   : $reason" -ForegroundColor Yellow
                continue
            }

            Stop-WithReason $reason
        }

        'connection' {
            $serverBox = Wait-MtmById -Id 'ConnectionSetupWindow_MySqlServer' -What 'MySQL host field'
            Set-MtmText -Element $serverBox -Text ([string]$MySqlServer)
            Set-MtmText -Element (Wait-MtmById -Id 'ConnectionSetupWindow_MySqlPort' -What 'MySQL port field') -Text ([string]$MySqlPort)
            Set-MtmText -Element (Wait-MtmById -Id 'ConnectionSetupWindow_MySqlUser' -What 'MySQL user field') -Text ([string]$MySqlUser)
            Set-MtmText -Element (Wait-MtmById -Id 'ConnectionSetupWindow_MySqlPassword' -What 'MySQL password field') -Text ([string]$MySqlPassword)

            $notUsed = Wait-MtmById -Id 'ConnectionSetupWindow_VisualNotUsed' -What 'Infor Visual not-used box'
            $toggle = $notUsed.GetCurrentPattern($UiaToggle)
            if ($toggle.Current.ToggleState -ne 'On') { $toggle.Toggle() }

            Write-Host "connection: $MySqlServer`:$MySqlPort as $MySqlUser (Infor Visual not used)" -ForegroundColor DarkGray
            Invoke-MtmElement -Element (Wait-MtmById -Id 'ConnectionSetupWindow_Continue' -What 'Check and continue button') -What 'Check and continue'

            if (-not (Wait-AnyStageChange -CurrentStage 'connection')) {
                $status = Read-TextById -Id 'ConnectionSetupWindow_Status'
                Stop-WithReason "The connection details were not accepted. $status"
            }
        }

        'machinesetup' {
            $signInPanel = Find-VisibleById -Id 'MachineSetupWindow_SignInPanel'
            if ($signInPanel) {
                Set-MtmText -Element (Wait-MtmById -Id 'MachineSetupWindow_SignInName' -What 'setup sign-in field') -Text $Identifier
                Set-MtmText -Element (Wait-MtmById -Id 'MachineSetupWindow_Credential' -What 'setup PIN field') -Text $Pin
                Invoke-MtmElement -Element (Wait-MtmById -Id 'MachineSetupWindow_SignInButton' -What 'setup sign-in button') -What 'setup sign-in'
                Write-Host 'setup     : authorised a person' -ForegroundColor DarkGray
            }

            [void](Wait-MtmById -Id 'MachineSetupWindow_ConfigurationPanel' -What 'machine configuration panel')
            Set-MtmText -Element (Wait-MtmById -Id 'MachineSetupWindow_Location' -What 'location field') -Text $Location

            if ($Building) {
                $combo = Wait-MtmById -Id 'MachineSetupWindow_Building' -What 'building chooser'
                try {
                    $expand = $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
                    $expand.Expand()
                    Start-Sleep -Milliseconds 250
                    $item = Wait-MtmById -Id $Building -What "building '$Building'"
                    Invoke-MtmElement -Element $item -What "building '$Building'"
                }
                catch {
                    Write-Warning "The building could not be chosen: $($_.Exception.Message)"
                }
            }

            Invoke-MtmElement -Element (Wait-MtmById -Id 'MachineSetupWindow_SaveButton' -What 'Save button') -What 'Save'
            Write-Host 'setup     : saved this computer' -ForegroundColor DarkGray

            if (-not (Wait-AnyStageChange -CurrentStage 'machinesetup')) {
                $message = Read-TextById -Id 'MachineSetupWindow_Message'
                Stop-WithReason "This computer's setup was not saved. $message"
            }
        }

        'signin' {
            if (Find-VisibleById -Id 'SignInWindow_IdentifierPanel') {
                Set-MtmText -Element (Wait-MtmById -Id 'SignInWindow_Identifier' -What 'identifier field') -Text $Identifier
                Invoke-MtmElement -Element (Wait-MtmById -Id 'SignInWindow_ContinueButton' -What 'Continue button') -What 'Continue'

                # The second stage draws after the store answers the identifier, so it is waited for rather than
                # looked for once.
                $pinStage = Wait-VisibleById -Id 'SignInWindow_SignInPanel' -What 'PIN stage' -TimeoutSeconds 20
                if (-not $pinStage -and -not (Find-VisibleById -Id 'SignInWindow_PasswordPanel')) {
                    $message = Read-TextById -Id 'SignInWindow_Message'
                    Stop-WithReason "The identifier was not accepted. $message"
                }
            }

            if (Find-VisibleById -Id 'SignInWindow_SignInPanel') {
                Set-MtmText -Element (Wait-MtmById -Id 'SignInWindow_Credential' -What 'PIN field') -Text $Pin
                Invoke-MtmElement -Element (Wait-MtmById -Id 'SignInWindow_SignInButton' -What 'Sign in button') -What 'Sign in'
                Write-Host "signin    : $Identifier" -ForegroundColor DarkGray
            }

            $passwordPanel = Wait-VisibleById -Id 'SignInWindow_PasswordPanel' -What 'new PIN stage' -TimeoutSeconds 15
            if ($passwordPanel) {
                if ([string]::IsNullOrWhiteSpace($NewPin)) {
                    $message = Read-TextById -Id 'SignInWindow_PasswordMessage'
                    Stop-WithReason "The account must choose a new PIN. Pass -NewPin. $message"
                }

                Set-MtmText -Element (Wait-MtmById -Id 'SignInWindow_NewPassword' -What 'new PIN field') -Text $NewPin
                Set-MtmText -Element (Wait-MtmById -Id 'SignInWindow_ConfirmPassword' -What 'confirm PIN field') -Text $NewPin
                Invoke-MtmElement -Element (Wait-MtmById -Id 'SignInWindow_SubmitPasswordButton' -What 'submit new PIN button') -What 'Save new PIN'
                Write-Host 'signin    : saved the new PIN' -ForegroundColor DarkGray

                # The application starts a replacement on the new PIN, so the sign-in stage arrives again.
                $Pin = $NewPin
                $NewPin = ''
                continue
            }

            # Both stages have been submitted. The pipeline now does the store-backed work, and the next stage is
            # either the shell, a stated stop, or a stage this loop completes.
            if (-not (Wait-AnyStageChange -CurrentStage 'signin')) {
                $message = Read-TextById -Id 'SignInWindow_Message'
                Stop-WithReason "The sign-in was not accepted. $message"
            }
        }
    }
}
