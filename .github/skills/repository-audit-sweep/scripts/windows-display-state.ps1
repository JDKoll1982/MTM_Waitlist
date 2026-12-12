#requires -Version 5.1
<#
.SYNOPSIS
    Captures, verifies, and restores Windows display and selected accessibility settings.

.DESCRIPTION
    Captures active display modes, primary-display state, typed registry values used by
    Windows display/scaling/theme settings, the complete PerMonitorSettings registry
    subtree, and the live High Contrast state.

    New snapshots use schema version 3. Version 2 snapshots created by the previous
    version of this script remain readable and restorable (subject to the limits of the
    older snapshot format).

.PARAMETER Action
    save    Capture a snapshot to -Path.
    show    Print the current state as JSON.
    verify  Compare the current state with the snapshot in -Path.
    restore Restore the state in -Path, then verify the result.

.PARAMETER Path
    Snapshot JSON path. For parallel audit runs, use a unique path per run.

.PARAMETER OverwriteExisting
    Allow -Action save to replace an existing snapshot at -Path. Without this switch, save refuses
    to overwrite an existing file so the original run baseline is not accidentally replaced.

.PARAMETER AllowDifferentIdentity
    Permit restore when the snapshot was created under a different computer name or
    user name. This is intentionally opt-in because registry settings are restored to
    the current user's HKCU hive and display modes are machine-specific.

.EXAMPLE
    pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/windows-display-state.ps1 -Action save -Path .\audit-state.json

.EXAMPLE
    pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/windows-display-state.ps1 -Action verify -Path .\audit-state.json

.EXAMPLE
    pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/windows-display-state.ps1 -Action restore -Path .\audit-state.json -Confirm:$false

.EXITCODES
    0 = success / no difference / WhatIf skipped the requested change
    1 = verify found differences, or post-restore verification found remaining drift
    2 = invalid usage, unsupported platform, missing/unreadable snapshot, or operation failure

.NOTES
    - Run under the same Windows user that created the snapshot unless
      -AllowDifferentIdentity is explicitly supplied.
    - Some DPI/text-scale changes may not become fully effective until sign-out/sign-in.
    - Restoring a display mode can fail if the saved monitor is disconnected or the
      graphics driver no longer supports that mode.
    - A newly attached display is reported as drift; this script does not forcibly
      detach newly connected displays.
#>

[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Medium')]
param(
    [ValidateSet('save', 'show', 'verify', 'restore')]
    [string]$Action = 'show',

    [string]$Path = (Join-Path $env:TEMP 'mtm-repository-audit-windows-state.json'),

    [switch]$AllowDifferentIdentity,

    [switch]$OverwriteExisting,

    [ValidateRange(0, 30)]
    [int]$PostRestoreDelaySeconds = 2
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Registry paths are relative to HKEY_CURRENT_USER. Keeping them relative allows the
# script to use RegistryKey APIs and preserve the actual RegistryValueKind.
$script:RegistryRoot = $null
$script:PerMonitorSubKey = 'Control Panel\Desktop\PerMonitorSettings'

$script:RegistryDefinitions = @(
    [pscustomobject]@{ Id = 'AppliedDpi';           Path = 'Control Panel\Desktop\WindowMetrics'; Name = 'AppliedDPI' },
    [pscustomobject]@{ Id = 'LogPixels';            Path = 'Control Panel\Desktop';               Name = 'LogPixels' },
    [pscustomobject]@{ Id = 'Win8DpiScaling';       Path = 'Control Panel\Desktop';               Name = 'Win8DpiScaling' },
    [pscustomobject]@{ Id = 'MinAnimate';           Path = 'Control Panel\Desktop\WindowMetrics'; Name = 'MinAnimate' },
    [pscustomobject]@{ Id = 'TextScaleFactor';      Path = 'Software\Microsoft\Accessibility';   Name = 'TextScaleFactor' },
    [pscustomobject]@{ Id = 'AppsUseLightTheme';    Path = 'Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'; Name = 'AppsUseLightTheme' },
    [pscustomobject]@{ Id = 'SystemUsesLightTheme'; Path = 'Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'; Name = 'SystemUsesLightTheme' },
    [pscustomobject]@{ Id = 'HighContrastFlags';    Path = 'Control Panel\Accessibility\HighContrast'; Name = 'Flags' },
    [pscustomobject]@{ Id = 'HighContrastScheme';   Path = 'Control Panel\Accessibility\HighContrast'; Name = 'High Contrast Scheme' },
    [pscustomobject]@{ Id = 'PreHighContrastScheme';Path = 'Control Panel\Accessibility\HighContrast'; Name = 'Pre-High Contrast Scheme' }
)

# Native declarations. A unique type name avoids collisions when this script is dot-sourced
# or invoked more than once in the same PowerShell process.
if (-not ('AuditDisplayNativeV3' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class AuditDisplayNativeV3
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIGHCONTRAST
    {
        public uint cbSize;
        public uint dwFlags;
        public IntPtr lpszDefaultScheme;
    }

    public sealed class DisplayInfo
    {
        public string DeviceName;
        public string DeviceDescription;
        public bool IsPrimary;
        public DEVMODE Mode;
    }

    public sealed class HighContrastInfo
    {
        public uint Flags;
        public string Scheme;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")]
    private static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsExW")]
    private static extern bool EnumDisplaySettingsEx(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsExW")]
    private static extern int ChangeDisplaySettingsEx(string lpszDeviceName, ref DEVMODE lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsExW")]
    private static extern int ChangeDisplaySettingsExNull(string lpszDeviceName, IntPtr lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref HIGHCONTRAST pvParam, uint fWinIni);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "SendMessageTimeoutW")]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

    public const int ENUM_CURRENT_SETTINGS = -1;
    public const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x00000001;
    public const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x00000004;

    public const int DM_POSITION = 0x00000020;
    public const int DM_DISPLAYORIENTATION = 0x00000080;
    public const int DM_BITSPERPEL = 0x00040000;
    public const int DM_PELSWIDTH = 0x00080000;
    public const int DM_PELSHEIGHT = 0x00100000;
    public const int DM_DISPLAYFLAGS = 0x00200000;
    public const int DM_DISPLAYFREQUENCY = 0x00400000;
    public const int DM_DISPLAYFIXEDOUTPUT = unchecked((int)0x20000000);

    public const uint CDS_UPDATEREGISTRY = 0x00000001;
    public const uint CDS_TEST = 0x00000002;
    public const uint CDS_SET_PRIMARY = 0x00000010;
    public const uint CDS_NORESET = 0x10000000;
    public const int DISP_CHANGE_SUCCESSFUL = 0;

    public const uint SPI_GETHIGHCONTRAST = 0x0042;
    public const uint SPI_SETHIGHCONTRAST = 0x0043;
    public const uint SPIF_UPDATEINIFILE = 0x0001;
    public const uint SPIF_SENDCHANGE = 0x0002;
    public const uint HCF_HOTKEYAVAILABLE = 0x00000040;

    public const uint WM_SETTINGCHANGE = 0x001A;
    public const uint SMTO_ABORTIFHUNG = 0x0002;
    public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);

    public static List<DisplayInfo> GetAllActiveDisplays()
    {
        List<DisplayInfo> results = new List<DisplayInfo>();
        uint index = 0;

        while (true)
        {
            DISPLAY_DEVICE device = new DISPLAY_DEVICE();
            device.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));

            if (!EnumDisplayDevices(null, index, ref device, 0))
                break;

            index++;
            if ((device.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0)
                continue;

            DEVMODE mode = new DEVMODE();
            mode.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            if (!EnumDisplaySettingsEx(device.DeviceName, ENUM_CURRENT_SETTINGS, ref mode, 0))
                throw new InvalidOperationException("EnumDisplaySettingsEx could not read active display '" + device.DeviceName + "'. Refusing to create an incomplete snapshot.");

            DisplayInfo info = new DisplayInfo();
            info.DeviceName = device.DeviceName;
            info.DeviceDescription = device.DeviceString;
            info.IsPrimary = (device.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
            info.Mode = mode;
            results.Add(info);
        }

        if (results.Count == 0)
            throw new InvalidOperationException("EnumDisplaySettingsEx could not read a mode for any active display.");

        return results;
    }

    private static DEVMODE GetCurrentMode(string deviceName)
    {
        DEVMODE mode = new DEVMODE();
        mode.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
        if (!EnumDisplaySettingsEx(deviceName, ENUM_CURRENT_SETTINGS, ref mode, 0))
            throw new InvalidOperationException("Could not read the current display mode for '" + deviceName + "'.");
        return mode;
    }

    // Start from the driver's current DEVMODE, as recommended by the Windows API,
    // then replace only fields that were present in the captured snapshot.
    public static DEVMODE BuildRestoreMode(
        string deviceName,
        int sourceFields,
        int width,
        int height,
        int positionX,
        int positionY,
        int bitsPerPel,
        int frequency,
        int orientation,
        int fixedOutput,
        int displayFlags,
        bool includeDisplayFlags)
    {
        DEVMODE mode = GetCurrentMode(deviceName);
        int fields = 0;

        if ((sourceFields & DM_POSITION) != 0)
        {
            mode.dmPositionX = positionX;
            mode.dmPositionY = positionY;
            fields |= DM_POSITION;
        }
        if ((sourceFields & DM_DISPLAYORIENTATION) != 0)
        {
            mode.dmDisplayOrientation = orientation;
            fields |= DM_DISPLAYORIENTATION;
        }
        if ((sourceFields & DM_DISPLAYFIXEDOUTPUT) != 0)
        {
            mode.dmDisplayFixedOutput = fixedOutput;
            fields |= DM_DISPLAYFIXEDOUTPUT;
        }
        if ((sourceFields & DM_BITSPERPEL) != 0)
        {
            mode.dmBitsPerPel = bitsPerPel;
            fields |= DM_BITSPERPEL;
        }
        if ((sourceFields & DM_PELSWIDTH) != 0)
        {
            mode.dmPelsWidth = width;
            fields |= DM_PELSWIDTH;
        }
        if ((sourceFields & DM_PELSHEIGHT) != 0)
        {
            mode.dmPelsHeight = height;
            fields |= DM_PELSHEIGHT;
        }
        if ((sourceFields & DM_DISPLAYFREQUENCY) != 0)
        {
            mode.dmDisplayFrequency = frequency;
            fields |= DM_DISPLAYFREQUENCY;
        }
        if (includeDisplayFlags && (sourceFields & DM_DISPLAYFLAGS) != 0)
        {
            mode.dmDisplayFlags = displayFlags;
            fields |= DM_DISPLAYFLAGS;
        }

        if (fields == 0)
            throw new InvalidOperationException("The saved DEVMODE for '" + deviceName + "' contains no restorable display fields.");

        mode.dmFields = fields;
        mode.dmDriverExtra = 0; // No private driver-data buffer is supplied with this DEVMODE.
        mode.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
        return mode;
    }

    public static int TestDisplayMode(string deviceName, DEVMODE mode)
    {
        mode.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
        return ChangeDisplaySettingsEx(deviceName, ref mode, IntPtr.Zero, CDS_TEST, IntPtr.Zero);
    }

    public static int StageDisplayMode(string deviceName, DEVMODE mode, bool makePrimary)
    {
        mode.dmDriverExtra = 0; // No private driver-data buffer accompanies this structure.
        mode.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
        uint flags = CDS_UPDATEREGISTRY | CDS_NORESET;
        if (makePrimary)
            flags |= CDS_SET_PRIMARY;
        return ChangeDisplaySettingsEx(deviceName, ref mode, IntPtr.Zero, flags, IntPtr.Zero);
    }

    public static int CommitAllDisplayModes()
    {
        return ChangeDisplaySettingsExNull(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
    }

    public static HighContrastInfo GetHighContrastState()
    {
        HIGHCONTRAST state = new HIGHCONTRAST();
        state.cbSize = (uint)Marshal.SizeOf(typeof(HIGHCONTRAST));
        if (!SystemParametersInfo(SPI_GETHIGHCONTRAST, state.cbSize, ref state, 0))
            throw new InvalidOperationException("SPI_GETHIGHCONTRAST failed. Win32 error: " + Marshal.GetLastWin32Error());

        HighContrastInfo result = new HighContrastInfo();
        result.Flags = state.dwFlags;
        result.Scheme = null;

        if (state.lpszDefaultScheme != IntPtr.Zero)
        {
            try
            {
                result.Scheme = Marshal.PtrToStringUni(state.lpszDefaultScheme);
            }
            finally
            {
                // HIGHCONTRAST documentation specifies that this system-allocated
                // string must be released with LocalFree.
                LocalFree(state.lpszDefaultScheme);
            }
        }

        return result;
    }

    public static bool ApplyHighContrastState(uint flags, string scheme)
    {
        HIGHCONTRAST state = new HIGHCONTRAST();
        state.cbSize = (uint)Marshal.SizeOf(typeof(HIGHCONTRAST));
        // HCF_HOTKEYAVAILABLE is query-only and must not be sent back as a set flag.
        state.dwFlags = flags & ~HCF_HOTKEYAVAILABLE;
        state.lpszDefaultScheme = IntPtr.Zero;

        if (!String.IsNullOrEmpty(scheme))
            state.lpszDefaultScheme = Marshal.StringToHGlobalUni(scheme);

        try
        {
            return SystemParametersInfo(SPI_SETHIGHCONTRAST, state.cbSize, ref state, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }
        finally
        {
            if (state.lpszDefaultScheme != IntPtr.Zero)
                Marshal.FreeHGlobal(state.lpszDefaultScheme);
        }
    }

    public static void BroadcastSettingChange(string area)
    {
        UIntPtr result;
        SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, UIntPtr.Zero, area, SMTO_ABORTIFHUNG, 3000, out result);
    }
}
'@ -ErrorAction Stop | Out-Null
}

function Test-WindowsPlatform {
    if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
        throw 'This script requires Windows.'
    }
    if ($PSVersionTable.PSVersion -lt [version]'5.1') {
        throw 'PowerShell 5.1 or later is required.'
    }
}

function Get-RegistryValueSnapshot {
    param(
        [Parameter(Mandatory)][string]$SubKey,
        [Parameter(Mandatory)][string]$Name
    )

    $key = $script:RegistryRoot.OpenSubKey($SubKey, $false)
    if ($null -eq $key) {
        return [pscustomobject]@{ Exists = $false; Kind = $null; Value = $null }
    }

    try {
        $valueNames = @($key.GetValueNames())
        if ($valueNames -notcontains $Name) {
            return [pscustomobject]@{ Exists = $false; Kind = $null; Value = $null }
        }

        $kind = $key.GetValueKind($Name).ToString()
        $value = $key.GetValue(
            $Name,
            $null,
            [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames
        )
        # Newtonsoft/PowerShell JSON serializers may represent byte[] as Base64 text.
        # Normalize Binary and None values explicitly so the snapshot format is stable.
        if ($kind -in @('Binary', 'None')) {
            $value = [Convert]::ToBase64String([byte[]]$value)
        }
        return [pscustomobject]@{ Exists = $true; Kind = $kind; Value = $value }
    }
    finally {
        $key.Dispose()
    }
}

function Get-RegistryTreeSnapshot {
    param(
        [Parameter(Mandatory)][string]$SubKey,
        [string]$Name = ''
    )

    $key = $script:RegistryRoot.OpenSubKey($SubKey, $false)
    if ($null -eq $key) {
        return [pscustomobject]@{
            Name = $Name
            Exists = $false
            Values = @()
            SubKeys = @()
        }
    }

    try {
        $values = @(
            foreach ($valueName in @($key.GetValueNames() | Sort-Object)) {
                $valueKind = $key.GetValueKind($valueName).ToString()
                $valueData = $key.GetValue(
                    $valueName,
                    $null,
                    [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames
                )
                if ($valueKind -in @('Binary', 'None')) {
                    $valueData = [Convert]::ToBase64String([byte[]]$valueData)
                }
                [pscustomobject]@{
                    Name = $valueName
                    Kind = $valueKind
                    Value = $valueData
                }
            }
        )

        $children = @(
            foreach ($childName in @($key.GetSubKeyNames() | Sort-Object)) {
                $childPath = $SubKey + '\' + $childName
                Get-RegistryTreeSnapshot -SubKey $childPath -Name $childName
            }
        )

        return [pscustomobject]@{
            Name = $Name
            Exists = $true
            Values = $values
            SubKeys = $children
        }
    }
    finally {
        $key.Dispose()
    }
}

function Get-RegistrySnapshotValue {
    param(
        [Parameter(Mandatory)][object[]]$Snapshots,
        [Parameter(Mandatory)][string]$Id
    )

    $item = $Snapshots | Where-Object { $_.Id -eq $Id } | Select-Object -First 1
    if ($null -eq $item -or -not $item.Snapshot.Exists) {
        return $null
    }
    return $item.Snapshot.Value
}

function Get-LegacyPerMonitorView {
    $result = @()
    $root = $script:RegistryRoot.OpenSubKey($script:PerMonitorSubKey, $false)
    if ($null -eq $root) {
        return @()
    }

    try {
        foreach ($childName in @($root.GetSubKeyNames() | Sort-Object)) {
            $child = $root.OpenSubKey($childName, $false)
            if ($null -eq $child) { continue }
            try {
                $dpiValue = $null
                $logPixels = $null
                if (@($child.GetValueNames()) -contains 'DpiValue') {
                    $dpiValue = $child.GetValue('DpiValue', $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
                }
                if (@($child.GetValueNames()) -contains 'LogPixels') {
                    $logPixels = $child.GetValue('LogPixels', $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
                }
                $result += [pscustomobject]@{ Name = $childName; DpiValue = $dpiValue; LogPixels = $logPixels }
            }
            finally {
                $child.Dispose()
            }
        }
    }
    finally {
        $root.Dispose()
    }

    return ,@($result)
}

function Get-CapturedState {
    $activeDisplays = [AuditDisplayNativeV3]::GetAllActiveDisplays()

    $displays = @(
        foreach ($entry in $activeDisplays) {
            $mode = $entry.Mode
            [pscustomobject]@{
                DeviceName  = $entry.DeviceName
                Description = $entry.DeviceDescription
                IsPrimary   = [bool]$entry.IsPrimary
                Width       = [int]$mode.dmPelsWidth
                Height      = [int]$mode.dmPelsHeight
                PositionX   = [int]$mode.dmPositionX
                PositionY   = [int]$mode.dmPositionY
                BitsPerPel  = [int]$mode.dmBitsPerPel
                Frequency   = [int]$mode.dmDisplayFrequency
                Fields      = [int]$mode.dmFields
                DisplayFlags = [int]$mode.dmDisplayFlags
                FormName    = $mode.dmFormName
                Color       = [int]$mode.dmColor
                Duplex      = [int]$mode.dmDuplex
                Orientation = [int]$mode.dmDisplayOrientation
                FixedOutput = [int]$mode.dmDisplayFixedOutput
            }
        }
    )

    $registrySnapshots = @(
        foreach ($definition in $script:RegistryDefinitions) {
            [pscustomobject]@{
                Id = $definition.Id
                Path = $definition.Path
                Name = $definition.Name
                Snapshot = Get-RegistryValueSnapshot -SubKey $definition.Path -Name $definition.Name
            }
        }
    )

    $highContrastLive = [AuditDisplayNativeV3]::GetHighContrastState()
    $legacyHighContrast = [pscustomobject]@{
        Flags = Get-RegistrySnapshotValue -Snapshots $registrySnapshots -Id 'HighContrastFlags'
        HighContrastScheme = Get-RegistrySnapshotValue -Snapshots $registrySnapshots -Id 'HighContrastScheme'
        PreHighContrastScheme = Get-RegistrySnapshotValue -Snapshots $registrySnapshots -Id 'PreHighContrastScheme'
    }

    return [pscustomobject]@{
        SchemaVersion = 3
        CapturedAt = (Get-Date).ToString('o')
        Computer = $env:COMPUTERNAME
        User = [Environment]::UserName
        UserSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
        Displays = $displays
        RegistryValues = $registrySnapshots
        PerMonitorTree = Get-RegistryTreeSnapshot -SubKey $script:PerMonitorSubKey
        HighContrastLive = [pscustomobject]@{
            Flags = [uint32]$highContrastLive.Flags
            Scheme = $highContrastLive.Scheme
        }

        # Retain the version-2 surface fields so that older snapshots can be compared
        # against a current capture and restored by the compatibility path below.
        AppliedDpi = Get-RegistrySnapshotValue -Snapshots $registrySnapshots -Id 'AppliedDpi'
        LogPixels = Get-RegistrySnapshotValue -Snapshots $registrySnapshots -Id 'LogPixels'
        Win8DpiScaling = Get-RegistrySnapshotValue -Snapshots $registrySnapshots -Id 'Win8DpiScaling'
        MinAnimate = Get-RegistrySnapshotValue -Snapshots $registrySnapshots -Id 'MinAnimate'
        TextScaleFactor = Get-RegistrySnapshotValue -Snapshots $registrySnapshots -Id 'TextScaleFactor'
        AppsUseLightTheme = Get-RegistrySnapshotValue -Snapshots $registrySnapshots -Id 'AppsUseLightTheme'
        SystemUsesLightTheme = Get-RegistrySnapshotValue -Snapshots $registrySnapshots -Id 'SystemUsesLightTheme'
        HighContrast = $legacyHighContrast
        PerMonitor = Get-LegacyPerMonitorView
    }
}

function ConvertTo-ComparableJson {
    param([AllowNull()][object]$Value)
    return ConvertTo-Json -InputObject $Value -Compress -Depth 40
}

function Format-DisplayValue {
    param([AllowNull()][object]$Value)
    if ($null -eq $Value) { return '<missing>' }
    return [string]$Value
}

function Compare-DisplayState {
    param(
        [Parameter(Mandatory)][object]$Saved,
        [Parameter(Mandatory)][object]$Current,
        [Parameter(Mandatory)][System.Collections.Generic.List[string]]$Differences
    )

    $savedDisplays = @($Saved.Displays)
    $currentDisplays = @($Current.Displays)
    $savedNames = @($savedDisplays | ForEach-Object { [string]$_.DeviceName })
    $currentNames = @($currentDisplays | ForEach-Object { [string]$_.DeviceName })

    foreach ($savedDisplay in $savedDisplays) {
        $currentDisplay = $currentDisplays | Where-Object { $_.DeviceName -eq $savedDisplay.DeviceName } | Select-Object -First 1
        if ($null -eq $currentDisplay) {
            $Differences.Add("display '$($savedDisplay.DeviceName)' is no longer active (saved $($savedDisplay.Width)x$($savedDisplay.Height)@$($savedDisplay.Frequency)Hz)")
            continue
        }

        if ($savedDisplay.Width -ne $currentDisplay.Width -or $savedDisplay.Height -ne $currentDisplay.Height) {
            $Differences.Add("$($savedDisplay.DeviceName) resolution is $($currentDisplay.Width)x$($currentDisplay.Height); saved $($savedDisplay.Width)x$($savedDisplay.Height)")
        }
        if ($savedDisplay.BitsPerPel -ne $currentDisplay.BitsPerPel) {
            $Differences.Add("$($savedDisplay.DeviceName) bit depth is $($currentDisplay.BitsPerPel); saved $($savedDisplay.BitsPerPel)")
        }
        if ($savedDisplay.Orientation -ne $currentDisplay.Orientation) {
            $Differences.Add("$($savedDisplay.DeviceName) orientation is $($currentDisplay.Orientation); saved $($savedDisplay.Orientation)")
        }
        if ($savedDisplay.FixedOutput -ne $currentDisplay.FixedOutput) {
            $Differences.Add("$($savedDisplay.DeviceName) fixed-output mode is $($currentDisplay.FixedOutput); saved $($savedDisplay.FixedOutput)")
        }
        if ($savedDisplay.Frequency -ne $currentDisplay.Frequency) {
            $Differences.Add("$($savedDisplay.DeviceName) refresh rate is $($currentDisplay.Frequency)Hz; saved $($savedDisplay.Frequency)Hz")
        }
        if ($savedDisplay.PositionX -ne $currentDisplay.PositionX -or $savedDisplay.PositionY -ne $currentDisplay.PositionY) {
            $Differences.Add("$($savedDisplay.DeviceName) position is ($($currentDisplay.PositionX),$($currentDisplay.PositionY)); saved ($($savedDisplay.PositionX),$($savedDisplay.PositionY))")
        }
        if ($Saved.SchemaVersion -ge 3 -and $savedDisplay.PSObject.Properties.Name -contains 'IsPrimary' -and [bool]$savedDisplay.IsPrimary -ne [bool]$currentDisplay.IsPrimary) {
            $Differences.Add("$($savedDisplay.DeviceName) primary-display status is '$($currentDisplay.IsPrimary)'; saved '$($savedDisplay.IsPrimary)'")
        }
        if ($Saved.SchemaVersion -ge 3 -and $savedDisplay.PSObject.Properties.Name -contains 'DisplayFlags' -and $savedDisplay.DisplayFlags -ne $currentDisplay.DisplayFlags) {
            $Differences.Add("$($savedDisplay.DeviceName) display flags are '$($currentDisplay.DisplayFlags)'; saved '$($savedDisplay.DisplayFlags)'")
        }
    }

    foreach ($currentDisplay in $currentDisplays) {
        if ($savedNames -notcontains [string]$currentDisplay.DeviceName) {
            $Differences.Add("display '$($currentDisplay.DeviceName)' is newly active ($($currentDisplay.Width)x$($currentDisplay.Height)@$($currentDisplay.Frequency)Hz)")
        }
    }

    if ($savedDisplays.Count -ne $currentDisplays.Count) {
        $Differences.Add("active display count is $($currentDisplays.Count); saved $($savedDisplays.Count)")
    }
}

function Compare-State {
    param(
        [Parameter(Mandatory)][object]$Saved,
        [Parameter(Mandatory)][object]$Current
    )

    $differences = New-Object 'System.Collections.Generic.List[string]'
    Compare-DisplayState -Saved $Saved -Current $Current -Differences $differences

    if ([int]$Saved.SchemaVersion -ge 3) {
        $savedRegistry = @($Saved.RegistryValues)
        $currentRegistry = @($Current.RegistryValues)

        foreach ($savedItem in $savedRegistry) {
            $currentItem = $currentRegistry | Where-Object { $_.Id -eq $savedItem.Id } | Select-Object -First 1
            if ($null -eq $currentItem) {
                $differences.Add("registry snapshot '$($savedItem.Id)' is missing from the current capture")
                continue
            }

            $savedValue = $savedItem.Snapshot
            $currentValue = $currentItem.Snapshot
            if ([bool]$savedValue.Exists -ne [bool]$currentValue.Exists) {
                $savedText = if ($savedValue.Exists) { "present ($($savedValue.Kind))" } else { 'missing' }
                $currentText = if ($currentValue.Exists) { "present ($($currentValue.Kind))" } else { 'missing' }
                $differences.Add("registry '$($savedItem.Path)\$($savedItem.Name)' is $currentText; saved $savedText")
                continue
            }
            if (-not $savedValue.Exists) { continue }

            if ([string]$savedValue.Kind -ne [string]$currentValue.Kind) {
                $differences.Add("registry '$($savedItem.Path)\$($savedItem.Name)' kind is '$($currentValue.Kind)'; saved '$($savedValue.Kind)'")
            }
            if ((ConvertTo-ComparableJson $savedValue.Value) -ne (ConvertTo-ComparableJson $currentValue.Value)) {
                $differences.Add("registry '$($savedItem.Path)\$($savedItem.Name)' value is '$(Format-DisplayValue $currentValue.Value)'; saved '$(Format-DisplayValue $savedValue.Value)'")
            }
        }

        if ((ConvertTo-ComparableJson $Saved.PerMonitorTree) -ne (ConvertTo-ComparableJson $Current.PerMonitorTree)) {
            $differences.Add('PerMonitorSettings registry subtree differs from the saved snapshot (one or more keys, values, or registry types changed)')
        }

        if ([uint32]$Saved.HighContrastLive.Flags -ne [uint32]$Current.HighContrastLive.Flags) {
            $differences.Add("live High Contrast flags are '$($Current.HighContrastLive.Flags)'; saved '$($Saved.HighContrastLive.Flags)'")
        }
        if ([string]$Saved.HighContrastLive.Scheme -ne [string]$Current.HighContrastLive.Scheme) {
            $differences.Add("live High Contrast scheme is '$($Current.HighContrastLive.Scheme)'; saved '$($Saved.HighContrastLive.Scheme)'")
        }
    }
    else {
        # Version-2 compatibility: these snapshots contained raw values without their
        # RegistryValueKind, and only captured DpiValue / LogPixels in each monitor key.
        $legacyChecks = @(
            @{ Label = 'AppliedDPI'; Saved = $Saved.AppliedDpi; Current = $Current.AppliedDpi },
            @{ Label = 'LogPixels'; Saved = $Saved.LogPixels; Current = $Current.LogPixels },
            @{ Label = 'Win8DpiScaling'; Saved = $Saved.Win8DpiScaling; Current = $Current.Win8DpiScaling },
            @{ Label = 'MinAnimate'; Saved = $Saved.MinAnimate; Current = $Current.MinAnimate },
            @{ Label = 'text scale'; Saved = $Saved.TextScaleFactor; Current = $Current.TextScaleFactor },
            @{ Label = 'app theme'; Saved = $Saved.AppsUseLightTheme; Current = $Current.AppsUseLightTheme },
            @{ Label = 'system theme'; Saved = $Saved.SystemUsesLightTheme; Current = $Current.SystemUsesLightTheme },
            @{ Label = 'high contrast flags'; Saved = $Saved.HighContrast.Flags; Current = $Current.HighContrast.Flags },
            @{ Label = 'high contrast scheme'; Saved = $Saved.HighContrast.HighContrastScheme; Current = $Current.HighContrast.HighContrastScheme },
            @{ Label = 'pre-high contrast scheme'; Saved = $Saved.HighContrast.PreHighContrastScheme; Current = $Current.HighContrast.PreHighContrastScheme }
        )

        foreach ($check in $legacyChecks) {
            if ((ConvertTo-ComparableJson $check.Saved) -ne (ConvertTo-ComparableJson $check.Current)) {
                $differences.Add("$($check.Label) is '$(Format-DisplayValue $check.Current)'; saved '$(Format-DisplayValue $check.Saved)'")
            }
        }

        $savedMonitors = @($Saved.PerMonitor)
        $currentMonitors = @($Current.PerMonitor)
        foreach ($savedMonitor in $savedMonitors) {
            $currentMonitor = $currentMonitors | Where-Object { $_.Name -eq $savedMonitor.Name } | Select-Object -First 1
            if ($null -eq $currentMonitor) {
                $differences.Add("PerMonitor '$($savedMonitor.Name)' is missing")
                continue
            }
            foreach ($propertyName in @('DpiValue', 'LogPixels')) {
                if ((ConvertTo-ComparableJson $savedMonitor.$propertyName) -ne (ConvertTo-ComparableJson $currentMonitor.$propertyName)) {
                    $differences.Add("PerMonitor '$($savedMonitor.Name)' $propertyName is '$($currentMonitor.$propertyName)'; saved '$($savedMonitor.$propertyName)'")
                }
            }
        }
        foreach ($currentMonitor in $currentMonitors) {
            if (@($savedMonitors | Where-Object { $_.Name -eq $currentMonitor.Name }).Count -eq 0 -and
                ($null -ne $currentMonitor.DpiValue -or $null -ne $currentMonitor.LogPixels)) {
                $differences.Add("PerMonitor '$($currentMonitor.Name)' was added during the run")
            }
        }
    }

    return ,$differences
}

function ConvertTo-RegistryData {
    param(
        [Parameter(Mandatory)][object]$Value,
        [Parameter(Mandatory)][Microsoft.Win32.RegistryValueKind]$Kind
    )

    switch ($Kind.ToString()) {
        'String'       { return [string]$Value }
        'ExpandString' { return [string]$Value }
        'DWord'        { return [int]$Value }
        'QWord'        { return [long]$Value }
        'Binary'       {
            if ($Value -is [string]) { return [Convert]::FromBase64String($Value) }
            return [byte[]]@($Value | ForEach-Object { [byte]$_ })
        }
        'MultiString'  { return [string[]]@($Value | ForEach-Object { [string]$_ }) }
        'None'         {
            if ($Value -is [string]) { return [Convert]::FromBase64String($Value) }
            return [byte[]]@($Value | ForEach-Object { [byte]$_ })
        }
        default        { throw "Unsupported registry value kind '$Kind'. Refusing to write it as a different type." }
    }
}

function Set-RegistryValueOnKey {
    param(
        [Parameter(Mandatory)][Microsoft.Win32.RegistryKey]$Key,
        [Parameter(Mandatory)][object]$ValueSnapshot,
        [Parameter(Mandatory)][AllowEmptyString()][string]$ValueName
    )

    if (-not $ValueSnapshot.Exists) {
        $Key.DeleteValue($ValueName, $false)
        return
    }

    $kind = [Microsoft.Win32.RegistryValueKind]([Enum]::Parse([Microsoft.Win32.RegistryValueKind], [string]$ValueSnapshot.Kind, $true))
    $value = ConvertTo-RegistryData -Value $ValueSnapshot.Value -Kind $kind
    $Key.SetValue($ValueName, $value, $kind)
}

function Restore-RegistryValueSnapshot {
    param(
        [Parameter(Mandatory)][string]$SubKey,
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][object]$Snapshot
    )

    if (-not $Snapshot.Exists) {
        $key = $script:RegistryRoot.OpenSubKey($SubKey, $true)
        if ($null -ne $key) {
            try { $key.DeleteValue($Name, $false) }
            finally { $key.Dispose() }
        }
        return
    }

    $key = $script:RegistryRoot.CreateSubKey($SubKey)
    if ($null -eq $key) {
        throw "Could not open or create registry key HKCU:\$SubKey for writing."
    }
    try {
        Set-RegistryValueOnKey -Key $key -ValueSnapshot $Snapshot -ValueName $Name
    }
    finally {
        $key.Dispose()
    }
}

function Remove-RegistrySubKeyTree {
    param([Parameter(Mandatory)][string]$SubKey)

    $separator = $SubKey.LastIndexOf('\')
    if ($separator -lt 0) {
        $parentPath = ''
        $childName = $SubKey
    }
    else {
        $parentPath = $SubKey.Substring(0, $separator)
        $childName = $SubKey.Substring($separator + 1)
    }

    if ([string]::IsNullOrEmpty($parentPath)) {
        $parent = $script:RegistryRoot
        $disposeParent = $false
    }
    else {
        $parent = $script:RegistryRoot.OpenSubKey($parentPath, $true)
        $disposeParent = $true
    }

    if ($null -eq $parent) { return }
    try {
        if (@($parent.GetSubKeyNames()) -contains $childName) {
            $parent.DeleteSubKeyTree($childName)
        }
    }
    finally {
        if ($disposeParent) { $parent.Dispose() }
    }
}

function Restore-RegistryTreeSnapshot {
    param(
        [Parameter(Mandatory)][string]$SubKey,
        [Parameter(Mandatory)][object]$Snapshot
    )

    if (-not $Snapshot.Exists) {
        Remove-RegistrySubKeyTree -SubKey $SubKey
        return
    }

    $key = $script:RegistryRoot.CreateSubKey($SubKey)
    if ($null -eq $key) {
        throw "Could not create registry key HKCU:\$SubKey."
    }

    try {
        $savedValueNames = @($Snapshot.Values | ForEach-Object { [string]$_.Name })
        foreach ($existingValueName in @($key.GetValueNames())) {
            if ($savedValueNames -notcontains [string]$existingValueName) {
                $key.DeleteValue($existingValueName, $false)
            }
        }

        foreach ($savedValue in @($Snapshot.Values)) {
            $valueSnapshot = [pscustomobject]@{
                Exists = $true
                Kind = $savedValue.Kind
                Value = $savedValue.Value
            }
            Set-RegistryValueOnKey -Key $key -ValueSnapshot $valueSnapshot -ValueName ([string]$savedValue.Name)
        }

        $savedChildNames = @($Snapshot.SubKeys | ForEach-Object { [string]$_.Name })
        foreach ($existingChildName in @($key.GetSubKeyNames())) {
            if ($savedChildNames -notcontains [string]$existingChildName) {
                $key.DeleteSubKeyTree($existingChildName)
            }
        }
    }
    finally {
        $key.Dispose()
    }

    foreach ($childSnapshot in @($Snapshot.SubKeys)) {
        $childPath = $SubKey + '\' + [string]$childSnapshot.Name
        Restore-RegistryTreeSnapshot -SubKey $childPath -Snapshot $childSnapshot
    }
}

function Restore-DisplayModes {
    param([Parameter(Mandatory)][object]$Saved)

    $currentDisplays = [AuditDisplayNativeV3]::GetAllActiveDisplays()
    $currentNames = @($currentDisplays | ForEach-Object { [string]$_.DeviceName })
    $currentPrimaryName = $null
    $currentPrimary = $currentDisplays | Where-Object { $_.IsPrimary } | Select-Object -First 1
    if ($null -ne $currentPrimary) { $currentPrimaryName = [string]$currentPrimary.DeviceName }

    $plan = @()
    foreach ($savedDisplay in @($Saved.Displays)) {
        if ($currentNames -notcontains [string]$savedDisplay.DeviceName) {
            throw "Cannot restore display '$($savedDisplay.DeviceName)' because it is not currently active. Connect the saved display and try again."
        }

        $includeDisplayFlags = $savedDisplay.PSObject.Properties.Name -contains 'DisplayFlags'
        $mode = [AuditDisplayNativeV3]::BuildRestoreMode(
            [string]$savedDisplay.DeviceName,
            [int]$savedDisplay.Fields,
            [int]$savedDisplay.Width,
            [int]$savedDisplay.Height,
            [int]$savedDisplay.PositionX,
            [int]$savedDisplay.PositionY,
            [int]$savedDisplay.BitsPerPel,
            [int]$savedDisplay.Frequency,
            [int]$savedDisplay.Orientation,
            [int]$savedDisplay.FixedOutput,
            $(if ($includeDisplayFlags) { [int]$savedDisplay.DisplayFlags } else { 0 }),
            [bool]$includeDisplayFlags
        )

        $testResult = [AuditDisplayNativeV3]::TestDisplayMode([string]$savedDisplay.DeviceName, $mode)
        if ($testResult -ne [AuditDisplayNativeV3]::DISP_CHANGE_SUCCESSFUL) {
            throw "The graphics driver rejected the saved mode for '$($savedDisplay.DeviceName)' during preflight (code $testResult). No display modes have been staged."
        }

        $makePrimary = $false
        if ($savedDisplay.PSObject.Properties.Name -contains 'IsPrimary') {
            $makePrimary = [bool]$savedDisplay.IsPrimary
        }
        elseif ($currentPrimaryName -eq [string]$savedDisplay.DeviceName) {
            # Version-2 snapshots did not record which display was primary. Preserve the
            # currently selected primary rather than guessing from monitor order.
            $makePrimary = $true
        }

        $plan += [pscustomobject]@{
            DeviceName = [string]$savedDisplay.DeviceName
            Mode = $mode
            IsPrimary = $makePrimary
        }
    }

    # All saved modes are tested before any registry update is staged. If a stage or
    # commit fails, best-effort restage the original live modes so we do not knowingly
    # leave a partially updated multi-monitor layout in the user's profile.
    try {
        foreach ($item in $plan) {
            $stageResult = [AuditDisplayNativeV3]::StageDisplayMode($item.DeviceName, $item.Mode, [bool]$item.IsPrimary)
            if ($stageResult -ne [AuditDisplayNativeV3]::DISP_CHANGE_SUCCESSFUL) {
                throw "ChangeDisplaySettingsEx could not stage '$($item.DeviceName)' (code $stageResult)."
            }
        }

        if ($plan.Count -gt 0) {
            $commitResult = [AuditDisplayNativeV3]::CommitAllDisplayModes()
            if ($commitResult -ne [AuditDisplayNativeV3]::DISP_CHANGE_SUCCESSFUL) {
                throw "ChangeDisplaySettingsEx could not commit the staged display modes (code $commitResult)."
            }
        }
    }
    catch {
        $originalFailure = $_.Exception.Message
        $rollbackErrors = New-Object 'System.Collections.Generic.List[string]'

        foreach ($currentDisplay in $currentDisplays) {
            $rollbackResult = [AuditDisplayNativeV3]::StageDisplayMode(
                [string]$currentDisplay.DeviceName,
                $currentDisplay.Mode,
                [bool]$currentDisplay.IsPrimary
            )
            if ($rollbackResult -ne [AuditDisplayNativeV3]::DISP_CHANGE_SUCCESSFUL) {
                $rollbackErrors.Add("$($currentDisplay.DeviceName): stage failed with code $rollbackResult")
            }
        }

        $rollbackCommit = [AuditDisplayNativeV3]::CommitAllDisplayModes()
        if ($rollbackCommit -ne [AuditDisplayNativeV3]::DISP_CHANGE_SUCCESSFUL) {
            $rollbackErrors.Add("commit failed with code $rollbackCommit")
        }

        if ($rollbackErrors.Count -eq 0) {
            throw "Display restore failed: $originalFailure The original live display modes were restaged as a rollback."
        }
        throw "Display restore failed: $originalFailure Rollback was incomplete: $($rollbackErrors -join '; '). Check Windows Display Settings before continuing."
    }
}

function Set-LegacyRegistryValue {
    param(
        [Parameter(Mandatory)][string]$SubKey,
        [Parameter(Mandatory)][string]$Name,
        [AllowNull()][object]$Value
    )

    $existing = Get-RegistryValueSnapshot -SubKey $SubKey -Name $Name
    if ($null -eq $Value) {
        if ($existing.Exists) {
            Restore-RegistryValueSnapshot -SubKey $SubKey -Name $Name -Snapshot ([pscustomobject]@{ Exists = $false; Kind = $null; Value = $null })
        }
        return
    }

    if ($existing.Exists) {
        $kind = [Microsoft.Win32.RegistryValueKind]([Enum]::Parse([Microsoft.Win32.RegistryValueKind], [string]$existing.Kind, $true))
    }
    elseif ($Value -is [string]) {
        $kind = [Microsoft.Win32.RegistryValueKind]::String
    }
    else {
        $kind = [Microsoft.Win32.RegistryValueKind]::DWord
    }

    $newSnapshot = [pscustomobject]@{ Exists = $true; Kind = [string]$kind; Value = $Value }
    Restore-RegistryValueSnapshot -SubKey $SubKey -Name $Name -Snapshot $newSnapshot
}

function Restore-Version2State {
    param([Parameter(Mandatory)][object]$Saved)

    # Legacy v2 state did not preserve registry kinds. Preserve an existing kind when
    # possible; otherwise infer the common Windows type from the saved JSON value.
    Set-LegacyRegistryValue -SubKey 'Control Panel\Desktop\WindowMetrics' -Name 'AppliedDPI' -Value $Saved.AppliedDpi
    Set-LegacyRegistryValue -SubKey 'Control Panel\Desktop' -Name 'LogPixels' -Value $Saved.LogPixels
    Set-LegacyRegistryValue -SubKey 'Control Panel\Desktop' -Name 'Win8DpiScaling' -Value $Saved.Win8DpiScaling
    Set-LegacyRegistryValue -SubKey 'Control Panel\Desktop\WindowMetrics' -Name 'MinAnimate' -Value $Saved.MinAnimate
    Set-LegacyRegistryValue -SubKey 'Software\Microsoft\Accessibility' -Name 'TextScaleFactor' -Value $Saved.TextScaleFactor
    Set-LegacyRegistryValue -SubKey 'Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' -Name 'AppsUseLightTheme' -Value $Saved.AppsUseLightTheme
    Set-LegacyRegistryValue -SubKey 'Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' -Name 'SystemUsesLightTheme' -Value $Saved.SystemUsesLightTheme

    if ($null -ne $Saved.HighContrast.Flags) {
        $flags = [uint32]([int]$Saved.HighContrast.Flags)
        $scheme = [string]$Saved.HighContrast.HighContrastScheme
        $applied = [AuditDisplayNativeV3]::ApplyHighContrastState($flags, $scheme)
        if (-not $applied) {
            throw "SPI_SETHIGHCONTRAST failed while restoring a version-2 snapshot. Win32 error: $([System.Runtime.InteropServices.Marshal]::GetLastWin32Error())"
        }
    }

    Set-LegacyRegistryValue -SubKey 'Control Panel\Accessibility\HighContrast' -Name 'Flags' -Value $Saved.HighContrast.Flags
    Set-LegacyRegistryValue -SubKey 'Control Panel\Accessibility\HighContrast' -Name 'High Contrast Scheme' -Value $Saved.HighContrast.HighContrastScheme
    Set-LegacyRegistryValue -SubKey 'Control Panel\Accessibility\HighContrast' -Name 'Pre-High Contrast Scheme' -Value $Saved.HighContrast.PreHighContrastScheme

    $savedMonitorNames = @($Saved.PerMonitor | ForEach-Object { [string]$_.Name })
    $root = $script:RegistryRoot.OpenSubKey($script:PerMonitorSubKey, $true)
    if ($null -ne $root) {
        try {
            foreach ($existingName in @($root.GetSubKeyNames())) {
                if ($savedMonitorNames -notcontains [string]$existingName) {
                    $root.DeleteSubKeyTree($existingName)
                }
            }
        }
        finally {
            $root.Dispose()
        }
    }

    foreach ($savedMonitor in @($Saved.PerMonitor)) {
        $monitorPath = $script:PerMonitorSubKey + '\' + [string]$savedMonitor.Name
        Set-LegacyRegistryValue -SubKey $monitorPath -Name 'DpiValue' -Value $savedMonitor.DpiValue
        Set-LegacyRegistryValue -SubKey $monitorPath -Name 'LogPixels' -Value $savedMonitor.LogPixels
    }
}

function Restore-SavedState {
    param([Parameter(Mandatory)][object]$Saved)

    # Restore the live OS accessibility state first; typed registry snapshots are then
    # written so that the exact saved registry values/kinds remain authoritative.
    if ([int]$Saved.SchemaVersion -ge 3) {
        Restore-DisplayModes -Saved $Saved

        if ($null -ne $Saved.HighContrastLive -and $null -ne $Saved.HighContrastLive.Flags) {
            $applied = [AuditDisplayNativeV3]::ApplyHighContrastState([uint32]$Saved.HighContrastLive.Flags, [string]$Saved.HighContrastLive.Scheme)
            if (-not $applied) {
                throw "SPI_SETHIGHCONTRAST failed. Win32 error: $([System.Runtime.InteropServices.Marshal]::GetLastWin32Error())"
            }
        }

        foreach ($item in @($Saved.RegistryValues)) {
            Restore-RegistryValueSnapshot -SubKey ([string]$item.Path) -Name ([string]$item.Name) -Snapshot $item.Snapshot
        }
        Restore-RegistryTreeSnapshot -SubKey $script:PerMonitorSubKey -Snapshot $Saved.PerMonitorTree
    }
    else {
        Restore-DisplayModes -Saved $Saved
        Restore-Version2State -Saved $Saved
    }

    # SPI_SETHIGHCONTRAST and ChangeDisplaySettingsEx already notify Windows about their
    # respective changes. These additional broadcasts refresh shell/theme/metric readers.
    [AuditDisplayNativeV3]::BroadcastSettingChange('ImmersiveColorSet')
    [AuditDisplayNativeV3]::BroadcastSettingChange('Software\Microsoft\Accessibility')
    [AuditDisplayNativeV3]::BroadcastSettingChange('WindowMetrics')
    [AuditDisplayNativeV3]::BroadcastSettingChange('Control Panel\Desktop')
}

function Read-SavedFile {
    param([Parameter(Mandatory)][string]$FilePath)

    if (-not (Test-Path -LiteralPath $FilePath -PathType Leaf)) {
        throw [System.IO.FileNotFoundException]::new("Saved state file not found: $FilePath")
    }

    $raw = [System.IO.File]::ReadAllText([System.IO.Path]::GetFullPath($FilePath), [System.Text.Encoding]::UTF8)
    if ([string]::IsNullOrWhiteSpace($raw)) {
        throw [System.InvalidOperationException]::new("Saved state file is empty: $FilePath")
    }

    $parsed = ConvertFrom-Json -InputObject $raw -ErrorAction Stop
    if ($null -eq $parsed -or $null -eq $parsed.Displays) {
        throw [System.InvalidOperationException]::new("Saved state file has an invalid schema: $FilePath")
    }

    if ($parsed.PSObject.Properties.Name -notcontains 'SchemaVersion') {
        throw [System.InvalidOperationException]::new("Saved state file does not contain SchemaVersion: $FilePath")
    }
    if ([int]$parsed.SchemaVersion -notin @(2, 3)) {
        throw [System.InvalidOperationException]::new("Unsupported snapshot schema version '$($parsed.SchemaVersion)'. Supported versions: 2 and 3.")
    }
    $savedDisplayRecords = @($parsed.Displays)
    if ($savedDisplayRecords.Count -eq 0) {
        throw [System.InvalidOperationException]::new("Saved state file contains no display records: $FilePath")
    }
    $displayNames = @($savedDisplayRecords | ForEach-Object { [string]$_.DeviceName })
    if ($displayNames | Where-Object { [string]::IsNullOrWhiteSpace($_) } | Select-Object -First 1) {
        throw [System.InvalidOperationException]::new("Saved state file contains a display without a device name: $FilePath")
    }
    if (@($displayNames | Sort-Object -Unique).Count -ne $displayNames.Count) {
        throw [System.InvalidOperationException]::new("Saved state file contains duplicate display device names: $FilePath")
    }
    foreach ($displayRecord in $savedDisplayRecords) {
        if ([int]$displayRecord.Width -le 0 -or [int]$displayRecord.Height -le 0) {
            throw [System.InvalidOperationException]::new("Saved display '$($displayRecord.DeviceName)' has an invalid resolution: $FilePath")
        }
    }
    if ([int]$parsed.SchemaVersion -ge 3 -and
        ($parsed.PSObject.Properties.Name -notcontains 'RegistryValues' -or
         $parsed.PSObject.Properties.Name -notcontains 'PerMonitorTree' -or
         $parsed.PSObject.Properties.Name -notcontains 'HighContrastLive' -or
         $parsed.PSObject.Properties.Name -notcontains 'UserSid')) {
        throw [System.InvalidOperationException]::new("Version-3 snapshot is missing one or more required state sections: $FilePath")
    }
    if ([int]$parsed.SchemaVersion -ge 3) {
        if ($null -eq $parsed.RegistryValues -or @($parsed.RegistryValues).Count -eq 0 -or
            $null -eq $parsed.PerMonitorTree -or $null -eq $parsed.HighContrastLive -or
            $null -eq $parsed.HighContrastLive.Flags -or [string]::IsNullOrWhiteSpace([string]$parsed.UserSid)) {
            throw [System.InvalidOperationException]::new("Version-3 snapshot contains an empty or invalid required state section: $FilePath")
        }
        $primaryCount = @($savedDisplayRecords | Where-Object { [bool]$_.IsPrimary }).Count
        if ($primaryCount -ne 1) {
            throw [System.InvalidOperationException]::new("Version-3 snapshot must identify exactly one primary display: $FilePath")
        }
    }

    return $parsed
}

function Write-SnapshotAtomically {
    param(
        [Parameter(Mandatory)][object]$State,
        [Parameter(Mandatory)][string]$FilePath
    )

    $fullPath = [System.IO.Path]::GetFullPath($FilePath)
    $directory = [System.IO.Path]::GetDirectoryName($fullPath)
    if (-not [System.IO.Directory]::Exists($directory)) {
        [System.IO.Directory]::CreateDirectory($directory) | Out-Null
    }

    $json = ConvertTo-Json -InputObject $State -Depth 40
    $tempPath = Join-Path $directory ('.' + [System.IO.Path]::GetFileName($fullPath) + '.' + [guid]::NewGuid().ToString('N') + '.tmp')
    $encoding = New-Object -TypeName System.Text.UTF8Encoding -ArgumentList @($false)

    try {
        [System.IO.File]::WriteAllText($tempPath, $json, $encoding)
        if ([System.IO.File]::Exists($fullPath)) {
            [System.IO.File]::Replace($tempPath, $fullPath, $null)
        }
        else {
            [System.IO.File]::Move($tempPath, $fullPath)
        }
    }
    finally {
        if ([System.IO.File]::Exists($tempPath)) {
            [System.IO.File]::Delete($tempPath)
        }
    }

    return $fullPath
}

function Assert-SnapshotIdentity {
    param(
        [Parameter(Mandatory)][object]$Saved,
        [switch]$AllowDifferent
    )

    $savedComputer = [string]$Saved.Computer
    $savedUser = [string]$Saved.User
    $currentComputer = [string]$env:COMPUTERNAME
    $currentUser = [string][Environment]::UserName
    $savedUserSid = if ($Saved.PSObject.Properties.Name -contains 'UserSid') { [string]$Saved.UserSid } else { '' }
    $currentUserSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value

    $identityDiffers = ($savedComputer -and $savedComputer -ne $currentComputer) -or
                       ($savedUser -and $savedUser -ne $currentUser) -or
                       ($savedUserSid -and $savedUserSid -ne $currentUserSid)
    if ($identityDiffers -and -not $AllowDifferent) {
        throw "Snapshot identity mismatch. Snapshot: '$savedComputer\$savedUser' (SID '$savedUserSid'); current: '$currentComputer\$currentUser' (SID '$currentUserSid'). Restore was blocked. Use -AllowDifferentIdentity only when this cross-machine/user restore is intentional."
    }
}

function Write-Differences {
    param([Parameter(Mandatory)][System.Collections.Generic.List[string]]$Differences)

    [Console]::Error.WriteLine("FAIL: Found {0} difference(s) from the saved snapshot:", $Differences.Count)
    foreach ($difference in $Differences) {
        [Console]::Error.WriteLine('  - ' + $difference)
    }
}

try {
    Test-WindowsPlatform
    $script:RegistryRoot = [Microsoft.Win32.Registry]::CurrentUser

    if ([string]::IsNullOrWhiteSpace($Path)) {
        throw 'Path cannot be empty.'
    }

    switch ($Action) {
        'show' {
            $current = Get-CapturedState
            ConvertTo-Json -InputObject $current -Depth 40
            exit 0
        }

        'save' {
            $fullPath = [System.IO.Path]::GetFullPath($Path)
            if (Test-Path -LiteralPath $fullPath -PathType Container) {
                throw "Snapshot path points to a directory, not a file: $fullPath"
            }
            if ((Test-Path -LiteralPath $fullPath -PathType Leaf) -and -not $OverwriteExisting) {
                throw "Snapshot already exists: $fullPath. Choose a new path or pass -OverwriteExisting intentionally."
            }
            if (-not $PSCmdlet.ShouldProcess($fullPath, 'Write Windows display-state snapshot')) {
                Write-Output "Skipped snapshot write: $fullPath"
                exit 0
            }
            $current = Get-CapturedState
            $writtenPath = Write-SnapshotAtomically -State $current -FilePath $fullPath
            Write-Output "Saved Windows display state (schema $($current.SchemaVersion)) to $writtenPath"
            exit 0
        }

        'verify' {
            $saved = Read-SavedFile -FilePath $Path
            $current = Get-CapturedState
            $differences = Compare-State -Saved $saved -Current $current
            if ($differences.Count -eq 0) {
                Write-Output 'PASS: Current Windows display and accessibility state matches the saved snapshot.'
                exit 0
            }
            Write-Differences -Differences $differences
            exit 1
        }

        'restore' {
            $saved = Read-SavedFile -FilePath $Path
            Assert-SnapshotIdentity -Saved $saved -AllowDifferent:$AllowDifferentIdentity

            if (-not $PSCmdlet.ShouldProcess("$env:COMPUTERNAME\$([Environment]::UserName)", "Restore Windows display and accessibility state from '$Path'")) {
                Write-Output "Skipped restore from $Path"
                exit 0
            }

            Restore-SavedState -Saved $saved
            if ($PostRestoreDelaySeconds -gt 0) {
                Start-Sleep -Seconds $PostRestoreDelaySeconds
            }

            $postRestore = Get-CapturedState
            $remainingDifferences = Compare-State -Saved $saved -Current $postRestore
            if ($remainingDifferences.Count -eq 0) {
                Write-Output "Restored and verified Windows display state from $Path"
                exit 0
            }

            [Console]::Error.WriteLine("Restore ran, but {0} difference(s) remain.", $remainingDifferences.Count)
            [Console]::Error.WriteLine('Some DPI or text-scale changes may require sign-out/sign-in; unavailable or newly attached displays may require manual adjustment.')
            Write-Differences -Differences $remainingDifferences
            exit 1
        }
    }
}
catch {
    $message = $_.Exception.Message
    if ($_.Exception.InnerException) {
        $message += ' Inner exception: ' + $_.Exception.InnerException.Message
    }
    [Console]::Error.WriteLine('ERROR: ' + $message)
    exit 2
}
