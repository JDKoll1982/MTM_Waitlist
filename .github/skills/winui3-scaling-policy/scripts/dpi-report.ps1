[CmdletBinding()]
param(
    [ValidateSet("Text", "Json")]
    [string]$Format = "Text",

    [string]$OutputPath
)

$ErrorActionPreference = "Stop"

# WinUI 3 DPI environment report.
# This reports Windows monitor scale settings; it does NOT render or test a WinUI app.
# Compatible target: Windows PowerShell 5.1 and PowerShell 7 on Windows.

if ($env:OS -ne "Windows_NT") {
    Write-Error "This report uses Windows display APIs and can only run on Windows."
    exit 1
}

# Enumerate monitors and query the Windows-configured scale factor through
# shcore.dll GetScaleFactorForMonitor. This avoids GetDpiForMonitor's
# DPI-awareness-dependent return behavior.
if (-not ("WinUi3DpiReport.MonitorNative" -as [type])) {
    $nativeSource = @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WinUi3DpiReport
{
    [StructLayout(LayoutKind.Sequential)]
    public struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MonitorInfoEx
    {
        public int cbSize;
        public NativeRect rcMonitor;
        public NativeRect rcWork;
        public uint dwFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    public sealed class MonitorRecord
    {
        public string DeviceName { get; set; }
        public int Left { get; set; }
        public int Top { get; set; }
        public int Right { get; set; }
        public int Bottom { get; set; }
        public int WorkLeft { get; set; }
        public int WorkTop { get; set; }
        public int WorkRight { get; set; }
        public int WorkBottom { get; set; }
        public bool IsPrimary { get; set; }
        public int ScalePercent { get; set; }
        public int ScaleQueryHResult { get; set; }
        public string ScaleQueryStatus { get; set; }
    }

    public static class MonitorNative
    {
        private const uint MONITORINFOF_PRIMARY = 1;

        private delegate bool MonitorEnumProc(
            IntPtr hMonitor,
            IntPtr hdcMonitor,
            ref NativeRect lprcMonitor,
            IntPtr dwData);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool EnumDisplayMonitors(
            IntPtr hdc,
            IntPtr lprcClip,
            MonitorEnumProc lpfnEnum,
            IntPtr dwData);

        [DllImport(
            "user32.dll",
            CharSet = CharSet.Unicode,
            EntryPoint = "GetMonitorInfoW",
            SetLastError = true)]
        private static extern bool GetMonitorInfo(
            IntPtr hMonitor,
            ref MonitorInfoEx lpmi);

        [DllImport("shcore.dll", SetLastError = false)]
        private static extern int GetScaleFactorForMonitor(
            IntPtr hMonitor,
            out int pScale);

        public static MonitorRecord[] GetMonitors()
        {
            List<MonitorRecord> records = new List<MonitorRecord>();

            MonitorEnumProc callback = delegate(
                IntPtr hMonitor,
                IntPtr hdcMonitor,
                ref NativeRect monitorRect,
                IntPtr dwData)
            {
                MonitorInfoEx info = new MonitorInfoEx();
                info.cbSize = Marshal.SizeOf(typeof(MonitorInfoEx));
                info.szDevice = String.Empty;

                bool infoOk = GetMonitorInfo(hMonitor, ref info);

                MonitorRecord record = new MonitorRecord();
                record.DeviceName = infoOk ? info.szDevice : "(monitor information unavailable)";
                record.Left = monitorRect.Left;
                record.Top = monitorRect.Top;
                record.Right = monitorRect.Right;
                record.Bottom = monitorRect.Bottom;
                record.WorkLeft = infoOk ? info.rcWork.Left : 0;
                record.WorkTop = infoOk ? info.rcWork.Top : 0;
                record.WorkRight = infoOk ? info.rcWork.Right : 0;
                record.WorkBottom = infoOk ? info.rcWork.Bottom : 0;
                record.IsPrimary = infoOk && (info.dwFlags & MONITORINFOF_PRIMARY) != 0;

                int scale;
                int hr = GetScaleFactorForMonitor(hMonitor, out scale);

                record.ScalePercent = scale;
                record.ScaleQueryHResult = hr;
                record.ScaleQueryStatus = (hr == 0 && scale > 0)
                    ? "Success"
                    : "Unavailable (HRESULT 0x" + hr.ToString("X8") + ")";

                records.Add(record);
                return true;
            };

            bool enumOk = EnumDisplayMonitors(
                IntPtr.Zero,
                IntPtr.Zero,
                callback,
                IntPtr.Zero);

            if (!enumOk)
            {
                throw new InvalidOperationException(
                    "EnumDisplayMonitors failed. Win32 error: " +
                    Marshal.GetLastWin32Error().ToString());
            }

            return records.ToArray();
        }
    }
}
'@

    Add-Type -TypeDefinition $nativeSource -Language CSharp
}

try {
    $nativeMonitors = [WinUi3DpiReport.MonitorNative]::GetMonitors()
}
catch {
    Write-Error "Unable to enumerate display monitors: $($_.Exception.Message)"
    exit 1
}

$monitors = @(
    foreach ($monitor in $nativeMonitors) {
        $width = $monitor.Right - $monitor.Left
        $height = $monitor.Bottom - $monitor.Top
        $workWidth = $monitor.WorkRight - $monitor.WorkLeft
        $workHeight = $monitor.WorkBottom - $monitor.WorkTop

        [PSCustomObject]@{
            DeviceName        = $monitor.DeviceName
            IsPrimary         = [bool]$monitor.IsPrimary
            ScalePercent      = if ($monitor.ScaleQueryStatus -eq "Success") {
                                    [int]$monitor.ScalePercent
                                } else {
                                    $null
                                }
            BoundsPixels      = [PSCustomObject]@{
                Left   = [int]$monitor.Left
                Top    = [int]$monitor.Top
                Width  = [int]$width
                Height = [int]$height
            }
            WorkAreaPixels    = [PSCustomObject]@{
                Left   = [int]$monitor.WorkLeft
                Top    = [int]$monitor.WorkTop
                Width  = [int]$workWidth
                Height = [int]$workHeight
            }
            ScaleQueryStatus  = $monitor.ScaleQueryStatus
            ScaleQueryHResult = ('0x{0:X8}' -f $monitor.ScaleQueryHResult)
        }
    }
)

$os = [Environment]::OSVersion.Version
$checklist = @(
    "Resize the app at its smallest supported width, medium width, and a wide width.",
    "Move the running window between monitors with different scale factors.",
    "Resize the window after moving it; check text, icons, borders, and custom-rendered surfaces.",
    "Change Windows display scale while the app is running, where the test environment permits it.",
    "Test system text scaling through 225%; check buttons, headings, identifiers, tables, and dialogs.",
    "Test Light, Dark, and High Contrast if supported by the application.",
    "Test keyboard-only navigation, focus visibility, and touch targets where applicable.",
    "Check dialogs and flyouts near monitor edges and at the smallest supported window size.",
    "If the app saves window bounds, disconnect a monitor and verify the window restores onto a visible work area."
)

$report = [PSCustomObject]@{
    ReportType       = "WinUI 3 display scale and manual verification report"
    Timestamp        = (Get-Date).ToString("o")
    ComputerName     = $env:COMPUTERNAME
    OperatingSystem  = [PSCustomObject]@{
        Platform   = [Environment]::OSVersion.Platform.ToString()
        Version    = $os.ToString()
        Build      = $os.Build
    }
    PowerShell       = $PSVersionTable.PSVersion.ToString()
    MonitorCount     = $monitors.Count
    Monitors         = $monitors
    ManualChecklist  = $checklist
    Limitations      = @(
        "Monitor scale values are a Windows display-configuration snapshot.",
        "This script does not launch, inspect, or render a WinUI 3 application.",
        "This report does not prove that the app responds correctly to XamlRoot.RasterizationScale changes.",
        "Monitor bounds are reported in the coordinate space returned by Windows display enumeration."
    )
}

if ($Format -eq "Json") {
    $output = $report | ConvertTo-Json -Depth 8

    if ($OutputPath) {
        $parent = Split-Path -Parent $OutputPath
        if ($parent -and -not (Test-Path -LiteralPath $parent)) {
            New-Item -ItemType Directory -Path $parent -Force | Out-Null
        }

        $output | Set-Content -LiteralPath $OutputPath -Encoding UTF8
        Write-Output "JSON report saved: $OutputPath"
    }
    else {
        Write-Output $output
    }
}
else {
    Write-Output ""
    Write-Output "=============================================="
    Write-Output " WINUI 3 DISPLAY SCALE REPORT"
    Write-Output "=============================================="
    Write-Output "Computer: $($report.ComputerName)"
    Write-Output "Windows:  $($os.ToString())"
    Write-Output "PowerShell: $($report.PowerShell)"
    Write-Output "Timestamp: $($report.Timestamp)"
    Write-Output "Monitors: $($report.MonitorCount)"

    foreach ($monitor in $monitors) {
        Write-Output ""
        Write-Output "Monitor: $($monitor.DeviceName)"
        Write-Output "  Primary: $($monitor.IsPrimary)"
        Write-Output "  Scale:   $(if ($null -ne $monitor.ScalePercent) { "$($monitor.ScalePercent)%" } else { $monitor.ScaleQueryStatus })"
        Write-Output "  Bounds:  $($monitor.BoundsPixels.Width) x $($monitor.BoundsPixels.Height) px"
        Write-Output "  Work:    $($monitor.WorkAreaPixels.Width) x $($monitor.WorkAreaPixels.Height) px"
    }

    Write-Output ""
    Write-Output "MANUAL APPLICATION TEST CHECKLIST"
    for ($i = 0; $i -lt $checklist.Count; $i++) {
        Write-Output ("  {0}. [ ] {1}" -f ($i + 1), $checklist[$i])
    }

    Write-Output ""
    Write-Output "LIMITATIONS"
    foreach ($limitation in $report.Limitations) {
        Write-Output "  - $limitation"
    }

    if ($OutputPath) {
        $parent = Split-Path -Parent $OutputPath
        if ($parent -and -not (Test-Path -LiteralPath $parent)) {
            New-Item -ItemType Directory -Path $parent -Force | Out-Null
        }

        $report | ConvertTo-Json -Depth 8 |
            Set-Content -LiteralPath $OutputPath -Encoding UTF8
        Write-Output ""
        Write-Output "JSON report saved: $OutputPath"
    }
}

if ($monitors.Count -eq 0) {
    exit 2
}

exit 0
