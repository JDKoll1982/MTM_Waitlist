# Changing display scale and text scale to test DPI — what works, what does not

Recorded 2026-12-11 on the home workstation (`%USERNAME% = johnk`, one 3440×1440 display at 96 DPI) while
running the `winui3-dpi-checklist` skill against `MTM_Waitlist`.

The owner's standing permission for this machine: **changing display scale and resolution for a test is
allowed, and every setting must be restored before the session ends.** Record the original value before
changing anything, and prove the restore by launching the app and measuring the launch window.

## Text scale — drivable, applies live

`HKCU\Software\Microsoft\Accessibility\TextScaleFactor` (DWORD, 100–225) changes the Windows "Make text bigger"
setting. It applies to the running app without a restart. The key had **no value at all** at 100% on this
machine, so the exact restore is to delete the value, not to write 100.

```powershell
New-Item -Path 'HKCU:\Software\Microsoft\Accessibility' -Force | Out-Null
Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Accessibility' -Name TextScaleFactor -Value 225 -Type DWord
# restore
Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Accessibility' -Name TextScaleFactor
```

## Display scale — not drivable from a script here

Three routes were tried and none applies the scale cleanly:

| Route | Result |
| --- | --- |
| Settings app (`ms-settings:display`) driven by UI Automation | **Impossible.** `SystemSettings` opens a `Windows.UI.Core.CoreWindow`; `AutomationElement.FromHandle(MainWindowHandle)` and `RootElement.FindFirst(Children, pid)` both expose **0 descendants**, so the Scale picker cannot be found. `winapp` fails on it too — see `docs/guides/guides-winapp-mcp.md` §3. |
| `HKCU\Control Panel\Desktop\PerMonitorSettings\<monitor>\DpiValue` + `WM_SETTINGCHANGE` broadcast | **No effect.** `AppliedDPI` stayed 96 and a freshly launched app still rendered at 100%. |
| `SystemParametersInfo(SPI_SETLOGICALDPIOVERRIDE = 0x009F, index, 0, SPIF_UPDATEINIFILE \| SPIF_SENDCHANGE)` | **Returns `True` and leaves the machine inconsistent.** `GetDpiForWindow` began reporting 144 while XAML rasterization stayed at 96, so WinUIEx's `WM_GETMINMAXINFO` minimum scaled to 360×1.5 = 540 px while the window drew at 100% — the splash opened 540×420 instead of 460×420. Revert with index 0. |

Scale index values: 0 = 100%, 1 = 125%, 2 = 150%, 3 = 175%, 4 = 200%.

**Restore recipe that was verified:**

```powershell
Set-ItemProperty -Path 'HKCU:\Control Panel\Desktop\PerMonitorSettings\<monitor>' -Name DpiValue -Value 0 -Type DWord
# SPI_SETLOGICALDPIOVERRIDE with 0 as well, then relaunch and measure
```

A restored machine opens the app's splash at **460×420** and its sign-in stage at **780×640** device pixels.

## Why the inconsistency matters beyond testing

`WindowEx.MinWidth`/`MinHeight` are effective pixels, but WinUIEx converts them with `GetDpiForWindow`, while
XAML lays out at `XamlRoot.RasterizationScale`. When those two disagree mid-transition, the minimum is
computed at the wrong scale. That is a WinUIEx/in-flight-DPI interaction, not an application defect — but it is
why a window can open at 540 px wide right after a scale override.

## What to report when a plateau cannot be exercised

Mark the plateau `NOT TESTED` with this reason rather than implying it passed: the Settings window exposes no
UIA tree, and the registry/SPI overrides either do nothing or leave the DPI state inconsistent. A person
changing the scale through Settings by hand is the only reliable route on this workstation.
