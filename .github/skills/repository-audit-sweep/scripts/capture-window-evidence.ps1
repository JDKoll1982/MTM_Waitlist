#requires -Version 5.1
<#
.SYNOPSIS
    Captures a target application's window with PrintWindow without activating it.
.DESCRIPTION
    Saves a PNG and a JSON sidecar with the process, window title, bounds, capture flag,
    and timestamp. No click, focus change, input injection, or business-data action occurs.
    PrintWindow is synchronous and some GPU-composited windows may return incomplete or
    blank images; always inspect the resulting PNG before treating it as evidence.
.PARAMETER ProcessId
    PID of the process whose MainWindowHandle should be captured.
.PARAMETER WindowHandle
    Optional explicit HWND (decimal or 0x-prefixed hexadecimal). Use when a process has
    more than one top-level window or MainWindowHandle is zero.
#>
[CmdletBinding()]
param(
    [int]$ProcessId,
    [string]$WindowHandle,
    [Parameter(Mandatory)][string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not ('AuditWindowCaptureNativeV1' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class AuditWindowCaptureNativeV1
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(IntPtr hWnd);
}
'@ -ErrorAction Stop | Out-Null
}

if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) { throw 'Window capture requires Windows.' }
if ([string]::IsNullOrWhiteSpace($WindowHandle) -and $ProcessId -le 0) {
    throw 'Specify -ProcessId, or provide -WindowHandle for a specific top-level window.'
}

$process = $null
$window = [IntPtr]::Zero
if (-not [string]::IsNullOrWhiteSpace($WindowHandle)) {
    if ($WindowHandle -match '^0[xX]([0-9a-fA-F]+)$') {
        $rawHandle = [Convert]::ToInt64($Matches[1], 16)
    }
    else {
        $rawHandle = [Int64]::Parse($WindowHandle, [Globalization.CultureInfo]::InvariantCulture)
    }
    $window = [IntPtr]::new($rawHandle)
}
else {
    try { $process = Get-Process -Id $ProcessId -ErrorAction Stop }
    catch { throw "Process ID $ProcessId was not found: $($_.Exception.Message)" }
    $window = $process.MainWindowHandle
    if ($window -eq [IntPtr]::Zero) {
        throw "Process $ProcessId has no MainWindowHandle. Supply -WindowHandle for the intended top-level window."
    }
}

if (-not [AuditWindowCaptureNativeV1]::IsWindow($window)) { throw "The supplied HWND is not a valid window: $window" }
[uint32]$windowProcessId = 0
[void][AuditWindowCaptureNativeV1]::GetWindowThreadProcessId($window, [ref]$windowProcessId)
if ($ProcessId -gt 0 -and $windowProcessId -ne [uint32]$ProcessId) {
    throw "HWND $window belongs to process $windowProcessId, not requested process $ProcessId."
}
if ($null -eq $process) {
    try { $process = Get-Process -Id ([int]$windowProcessId) -ErrorAction Stop } catch { $process = $null }
}

$rect = New-Object -TypeName 'AuditWindowCaptureNativeV1+RECT'
if (-not [AuditWindowCaptureNativeV1]::GetWindowRect($window, [ref]$rect)) {
    $lastError = [Runtime.InteropServices.Marshal]::GetLastWin32Error()
    throw "GetWindowRect failed for HWND $window (Win32 error $lastError)."
}
$width = $rect.Right - $rect.Left
$height = $rect.Bottom - $rect.Top
if ($width -le 0 -or $height -le 0 -or $width -gt 20000 -or $height -gt 20000) {
    throw "Window bounds are invalid or unreasonable: ${width}x${height}."
}

Add-Type -AssemblyName System.Drawing
$fullPath = [IO.Path]::GetFullPath($OutputPath)
if ([IO.Path]::GetExtension($fullPath) -ne '.png') { throw 'OutputPath must use a .png extension.' }
$sidecarPath = [IO.Path]::ChangeExtension($fullPath, '.json')
if ((Test-Path -LiteralPath $fullPath) -or (Test-Path -LiteralPath $sidecarPath)) {
    throw "Evidence file already exists. Refusing to overwrite: $fullPath"
}
$bitmap = [System.Drawing.Bitmap]::new($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$printFlags = [uint32]2 # Best-effort PW_RENDERFULLCONTENT; 0 is the documented full-window default.
$usedFallback = $false
try {
    $hdc = $graphics.GetHdc()
    try {
        $captured = [AuditWindowCaptureNativeV1]::PrintWindow($window, $hdc, $printFlags)
        if (-not $captured) {
            $usedFallback = $true
            $captured = [AuditWindowCaptureNativeV1]::PrintWindow($window, $hdc, [uint32]0)
            $printFlags = 0
        }
    }
    finally { $graphics.ReleaseHdc($hdc) }

    if (-not $captured) {
        $lastError = [Runtime.InteropServices.Marshal]::GetLastWin32Error()
        throw "PrintWindow failed for HWND $window (Win32 error $lastError)."
    }

    $parent = Split-Path -Parent $fullPath
    if (-not [string]::IsNullOrWhiteSpace($parent) -and -not (Test-Path -LiteralPath $parent)) {
        $null = New-Item -ItemType Directory -Path $parent -Force
    }
    $bitmap.Save($fullPath, [System.Drawing.Imaging.ImageFormat]::Png)
}
finally {
    $graphics.Dispose()
    $bitmap.Dispose()
}

$titleBuilder = New-Object System.Text.StringBuilder 1024
[void][AuditWindowCaptureNativeV1]::GetWindowText($window, $titleBuilder, $titleBuilder.Capacity)
$processName = if ($null -ne $process) { $process.ProcessName } else { $null }
$sidecar = [pscustomobject]@{
    CapturedAt = (Get-Date).ToString('o')
    ProcessId = [int]$windowProcessId
    ProcessName = $processName
    WindowHandle = ('0x{0:X}' -f $window.ToInt64())
    WindowTitle = $titleBuilder.ToString()
    IsVisible = [AuditWindowCaptureNativeV1]::IsWindowVisible($window)
    Bounds = [pscustomobject]@{ Left = $rect.Left; Top = $rect.Top; Right = $rect.Right; Bottom = $rect.Bottom; Width = $width; Height = $height }
    PrintWindowFlags = $printFlags
    UsedFallback = $usedFallback
    ImagePath = $fullPath
    Note = 'PrintWindow does not activate or focus the window. Inspect the PNG for blank or incomplete GPU-rendered content.'
}
$utf8 = [System.Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText($sidecarPath, (ConvertTo-Json -InputObject $sidecar -Depth 6), $utf8)

Write-Output "Captured HWND $($sidecar.WindowHandle) ($width x $height) to $fullPath"
Write-Output "Metadata: $sidecarPath"
