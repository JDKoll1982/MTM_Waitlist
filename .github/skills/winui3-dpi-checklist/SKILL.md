---
name: winui3-dpi-checklist
description: Report the current display scale and output the manual DPI verification checklist for a WinUI 3 app. Use when testing DPI scaling before a release, after changing XAML layouts, or when diagnosing blurry, clipped, or misaligned UI on high-DPI or multi-monitor setups.
compatibility: Windows 10/11 with PowerShell 7+ (pwsh). Read-only system inspection; does not modify OS display settings.
---

# WinUI 3 DPI Report & Verification Checklist

Follow these steps in order whenever this skill is triggered.

## 1. Run the DPI diagnostics script

Locate `scripts/dpi-report.ps1` inside this skill's directory and run it (it is read-only and never modifies display settings):

```powershell
pwsh -NoProfile -File "<skill-dir>/scripts/dpi-report.ps1"
```

Capture and summarize the output for the user:
- Current system DPI and equivalent scale percentage.
- Connected monitors, native/reported resolutions, and per-monitor DPI values.
- The target scale plateaus to verify (`100%`, `125%`, `150%`, `175%`, `200%`, up to `400%`).

## 2. Load and present the verification checklist

1. Read [references/checklist.md](./references/checklist.md).
2. Present the checklist items relevant to the user's current task (or print the full checklist if requested).
3. If the repository does not yet have a published copy at `docs/dpi-checklist.md` (or if it is outdated), offer to copy [references/checklist.md](./references/checklist.md) to `docs/dpi-checklist.md`.

## 3. Guide scale changes safely (Do NOT automate)

If the user needs to test across multiple DPI plateaus:

- **Never attempt to automate Windows display scaling** via UI automation (`winapp`), registry edits (`HKCU\Control Panel\Desktop\WindowMetrics` / per-monitor overrides), or `SPI_SETLOGICALDPIOVERRIDE`.
  - The Windows Display Settings UI runs in a `Windows.UI.Core.CoreWindow` without an accessible UIA tree.
  - Registry writes do not hot-apply, and `SPI_SETLOGICALDPIOVERRIDE` causes reported DPI and WinUI 3 XAML rasterization to desynchronize.
- **Instruct the user to change scale manually:**
  1. Record the starting scale percentage for each monitor from Step 1.
  2. Ask the user to open **Windows Settings → System → Display → Scale**, switch to the next plateau, and sign out/relaunch the app if Windows prompts to fix blurry apps.
  3. Re-run `scripts/dpi-report.ps1` after each switch to confirm the active DPI before inspecting the UI.
  4. Have the user restore all monitors to their original scale percentages when testing finishes, then run `scripts/dpi-report.ps1` one final time to verify restoration.

### Changing the scale on this workstation

The verified recipe — the three routes that fail, the inconsistent-DPI trap, how to capture without stealing
focus, and the restore steps — is `.github/memories/repo/display-scale-testing.md`. Read it before asking the
user to change any display setting.

## Common WinUI 3 DPI failure modes to flag during review

If inspecting XAML or C# layout code alongside this checklist, flag:
- **Hard-coded pixel dimensions** (`Width`/`Height` on containers or text blocks that clip at ≥150% scale) instead of `MinWidth`/`MinHeight`, `Grid` star/auto sizing, or `Viewbox`.
- **Missing Per-Monitor V2 DPI awareness** in `app.manifest` (`<dpiAwareness>PerMonitorV2</dpiAwareness>`).
- **Raster assets without scale qualifiers** (`.scale-100.png`, `.scale-150.png`, `.scale-200.png`) or vector `PathIcon`/`FontIcon` alternatives.
