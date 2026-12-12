---
name: winui3-scaling-audit
description: >-
  Audit a WinUI 3 repository for responsive-layout, effective-pixel/DPI,
  typography, spacing, theme, and legacy display-API risks. Run the bundled
  XML-aware XAML and heuristic C# scanner, inspect each finding in context,
  distinguish design choices from defects, and verify fixes with build and
  runtime checks. Use before changing layout infrastructure or claiming that
  a WinUI 3 page scales correctly.
---

# WinUI 3 responsive layout, theme, and DPI audit

## Purpose

Determine whether a WinUI 3 desktop application's UI adapts correctly to the
available window size, display scale, and active theme. Use the scanner as a
fast source-level first pass, then inspect the actual XAML/C# context and test
the running application where possible.

**Do not equate a scanner hit with a defect.** Numeric dimensions, numeric
font sizes, literal colors, and spacing values can all be intentional. The
audit must explain why a finding is problematic in its specific layout and
whether a change is justified.

## Run the scanner

From the repository root:

```powershell
pwsh -NoProfile -File .github\skills\winui3-scaling-audit\scripts\audit-scaling.ps1 -Path .
```

The script requires Windows PowerShell 5.1 or PowerShell 7+. It has no external
PowerShell-module dependencies. It scans `*.xaml` and `*.cs`; it does not build
the project or launch the application.

### Options

```powershell
# Text report to the console
pwsh -NoProfile -File .github\skills\winui3-scaling-audit\scripts\audit-scaling.ps1 -Path .

# JSON report written to a file
pwsh -NoProfile -File .github\skills\winui3-scaling-audit\scripts\audit-scaling.ps1 -Path . -Format Json -OutputPath .\artifacts\scaling-report.json

# Save a baseline for later comparisons
pwsh -NoProfile -File .github\skills\winui3-scaling-audit\scripts\audit-scaling.ps1 -Path . -WriteBaselinePath .\artifacts\scaling-baseline.json

# Compare with a saved baseline; line-number-only movement does not invalidate a match
pwsh -NoProfile -File .github\skills\winui3-scaling-audit\scripts\audit-scaling.ps1 -Path . -BaselinePath .\artifacts\scaling-baseline.json

# Fail with exit code 2 if new High-or-Critical findings exist
pwsh -NoProfile -File .github\skills\winui3-scaling-audit\scripts\audit-scaling.ps1 -Path . -BaselinePath .\artifacts\scaling-baseline.json -FailOnSeverity High

# Include generated files or tests in the scan
pwsh -NoProfile -File .github\skills\winui3-scaling-audit\scripts\audit-scaling.ps1 -Path . -IncludeGenerated -IncludeTests
```

`-OutputPath` writes a JSON report regardless of the console format. `-Format
Json` controls console output. `-WriteBaselinePath` writes the same report schema
for later comparison. The default exclusions include `bin`, `obj`, `.git`,
`.vs`, `packages`, `TestResults`, `node_modules`, and `artifacts`; generated
files and test directories are also excluded unless their switches are used.

### Exit codes

| Code | Meaning |
|---:|---|
| `0` | Scan completed and the configured severity threshold was not exceeded. |
| `1` | Invalid path/configuration, unreadable source, or XAML parse error made the scan incomplete. |
| `2` | `-FailOnSeverity` threshold was exceeded. |

When `-BaselinePath` is supplied, severity gating applies to **new findings**;
without a baseline it applies to all findings. `-FailOnSeverity None` disables
severity gating. Findings classified as `Informational` are the lowest severity.

## Scanner coverage and interpretation

The bundled script parses XAML as XML and performs heuristic C# source scanning.
It currently reports these patterns:

| Pattern | Default severity | Interpretation |
|---|---|---|
| Numeric XAML `FontSize` | Low | Typography consistency/text-fit review, not proof of a DPI or OS text-scaling defect. |
| Numeric XAML `Width` / `Height` | Medium | Review reflow and minimum-window behavior; fixed epx sizes may be correct. |
| Numeric `MinWidth`, `MaxWidth`, `MinHeight`, `MaxHeight` | Informational | Check whether constraints prevent useful resizing. |
| `Margin` / `Padding` outside the 4 epx convention | Informational | Design-system consistency review, not a WinUI requirement. |
| `Spacing`, `RowSpacing`, `ColumnSpacing` outside the 4 epx convention | Informational | Same spacing-token review. |
| Literal six/eight-digit hex on color/brush properties | Medium | Theme/contrast review; intentional brand and status colors may remain. |
| `DisplayInformation.GetForCurrentView()` in C# | High | Documented WinUI 3 desktop migration hazard. |
| `Window.Current` in C# | High | UWP current-window pattern; inspect and replace with the app's actual WinUI 3 `Window` instance where applicable. |
| Numeric C# `FontSize`, `Width`, or `Height` assignment | Low/Medium | Heuristic candidate; receiver type is not inferred. |
| Numeric C# `Thickness(...)` or spacing assignment outside the 4 epx convention | Informational | Design-token review. |
| C# `Color.FromArgb`, `Color.FromRgb`, or `ColorHelper.FromArgb` | Medium | Theme/contrast review; intentional colors may remain. |

The script also recognizes common XAML `Setter Property="..." Value="..."`
forms for the properties listed above. It reports file, line, rule, severity,
recommendation, and a short source excerpt. JSON includes stable-ish
fingerprints, rule/severity counts, and scan diagnostics.

## Technical rules the audit must follow

### 1. Effective pixels are not physical pixels

WinUI XAML layout dimensions such as `Width`, `Height`, `Margin`, and
`Padding` are expressed in effective pixels (epx). The framework applies display
scaling. A numeric dimension is therefore **not automatically a DPI defect**.

A fixed dimension can still cause a responsiveness defect when it prevents
content from shrinking, clips text, forces unnecessary scrolling, or breaks a
layout at a narrow window width. Judge it from the parent layout, content, and
supported window sizes. Do not replace every numeric dimension with `Auto` or
`*`.

Prefer an intentional mix of:

- `Auto` sizing for content-sized rows/columns and controls;
- `*` sizing for the remaining available space in a `Grid`;
- fixed epx dimensions for deliberate furniture such as icon columns and
  compact controls;
- `MinWidth`/`MaxWidth` and `MinHeight`/`MaxHeight` where constraints help
  rather than prevent reflow;
- scrolling for content that genuinely exceeds the available viewport.

### 2. DPI and display APIs

For an element-specific XAML scale in WinUI 3 desktop code, inspect the
corresponding element's `XamlRoot.RasterizationScale`. Check that `XamlRoot` is
available before using it. When code must respond to a scale change, inspect
subscription to `XamlRoot.Changed` and ensure event handlers are detached when
no longer needed or when the element's XamlRoot can change.

Do not manually multiply normal XAML layout dimensions by the rasterization
scale. Convert between epx and physical pixels only when a real interop boundary
requires it. For raw screen/window DPI work, use the appropriate HWND-based
Windows API for the target scenario; do not substitute a guessed global scale.

`DisplayInformation.GetForCurrentView()` is not merely discouraged: Microsoft's
WinUI 3 migration guidance states that it throws in WinUI 3 desktop apps because
there is no `CoreWindow`. The documented XAML alternative is
`XamlRoot.RasterizationScale`, with `XamlRoot.Changed` for responding to scale
changes. `DisplayInformation` has other desktop interop considerations, so do
not blanket-label every `DisplayInformation` reference as invalid; inspect the
specific API and intended use.

### 3. Typography and text fit

A numeric `FontSize` is not, by itself, proof that Windows text-size settings
will be ignored or that DPI scaling is broken. Review whether equivalent
controls use shared typography resources, whether text wraps or trims
appropriately, and whether fixed-height containers clip content. Prefer shared
styles/resources for consistency, but retain justified exceptions.

### 4. The 4 epx spacing convention

The 4 epx grid is an application design convention, not a XAML/WinUI technical
requirement. At common display scales such as 125%, 150%, 175%, and 200%,
4 epx multiples map to integer physical-pixel multiples (5, 6, 7, and 8
respectively). This can make a spacing system easier to keep visually
consistent, but it does not prove that every off-grid value renders badly.

Allow documented exceptions for optical alignment, borders, separators,
transforms, animations, and control-specific geometry. Resource references and
bindings are not evaluated by the scanner; inspect their definitions when
needed.

### 5. Theme and contrast handling

Prefer semantic brush resources and `{ThemeResource ...}` for values that must
respond to theme changes. Inspect `ResourceDictionary.ThemeDictionaries` for
appropriate `Default`, `Light`, and `HighContrast` resources where the app
supports them. Use system contrast colors and correct foreground/background
pairings for high-contrast behavior.

Do not replace every literal color indiscriminately. Brand colors, charts,
illustrations, severity indicators, and deliberate status colors can be
intentional. Confirm whether each color is decorative or conveys meaning, and
check the contrast-theme result before changing it.

### 6. Responsive behavior

Inspect page-level layout at the actual window sizes the application supports.
Use `VisualStateManager`, `AdaptiveTrigger`, or a different layout only where a
meaningful reflow/rearrangement is required. Confirm the placement of
`VisualStateManager.VisualStateGroups` according to the XAML layout guidance;
for automatic state-trigger behavior, the documented pattern places it on the
first child of the root.

Pay particular attention to navigation panes, tab headers, command bars, data
grids, multi-column forms, dialogs, and controls containing variable-length
text. Look for clipped content, overlapping controls, inaccessible actions,
forced horizontal scrolling, and controls that cannot shrink.

## Audit workflow

1. **Identify the actual project.** Inspect the `.csproj` target framework,
   Windows App SDK package/version, application entry point, window creation,
   navigation, shared resource dictionaries, theme setup, and custom controls.
2. **Run the scanner once before editing.** Save the baseline JSON or record
   the raw counts by rule and severity. Do not modify the source before the
   baseline is captured.
3. **Review every finding in context.** Open surrounding XAML/C# and identify
   the actual control, parent panel, binding/resource, and runtime purpose.
   Classify each hit as a defect, intentional exception, or false positive.
4. **Perform a manual architecture audit.** The scanner cannot prove responsive
   behavior or detect missing runtime event handling. Trace `XamlRoot` usage,
   window ownership, layout breakpoints, theme dictionaries, and resource
   references yourself.
5. **Plan the fixes.** Group related changes into small, reviewable batches.
   Explain expected behavior and side effects. Use the available `askUser`
   interaction to obtain approval before each proposed change. If that tool is
   unavailable, present the proposed changes and do not silently apply
   behavior-changing edits.
6. **Make the smallest correct change.** Preserve public names, bindings,
   event handlers, control names, keyboard behavior, and application workflow.
   Do not rename or restructure unrelated controls merely to reduce scanner
   counts.
7. **Build and test.** Run the repository's actual build/test commands. When
   possible, launch the app and inspect resizing, DPI transitions, themes, and
   accessibility behavior.
8. **Run the scanner again.** Compare before/after findings and explain every
   remaining high/medium candidate. A reduced hit count is not proof of a
   better UI if useful fixed dimensions or intentional colors were removed.
9. **Report what was and was not verified.** Never claim runtime/DPI/theme
   validation unless it was actually performed.

## Runtime verification matrix

Use the application's supported minimum window size and representative normal
and wide sizes. Do not assume that a single desktop screenshot proves
responsiveness.

| Dimension | Suggested checks |
|---|---|
| Window geometry | Minimum supported size, typical restored size, maximized, narrow and wide aspect ratios. |
| Display scaling | 100%, 125%, 150%, 175%, and 200%, where available. |
| Multi-monitor | Move the live window between monitors with different scale settings and observe layout/scale-dependent calculations. |
| Themes | Light, Dark, and Windows contrast themes where supported; switch theme while the app is running. |
| Content | Long labels, localized/variable-length text, empty states, validation errors, large table content, and dialogs. |
| Input/accessibility | Keyboard navigation, visible focus, accessible names, text clipping, and contrast. |

Record the actual environment and outcomes. If a scale or theme cannot be
configured in the available test environment, mark it `NOT TESTED` rather than
assuming it passes.

## Severity definitions

| Severity | Definition |
|---|---|
| Critical | Prevents startup or makes a core UI workflow unusable. The current source scanner does not automatically assign this severity. |
| High | Known WinUI 3 compatibility hazard or a confirmed issue that breaks a supported UI scenario. |
| Medium | Credible layout/theme risk requiring context review; not necessarily a defect. |
| Low | Typography or maintainability concern with limited immediate impact. |
| Informational | Design-system convention or intentional-value review. |

Severity is triage, not a verdict. Adjust it after contextual investigation and
explain the reason for any reclassification.

## Required final report

Include:

- project/Windows App SDK version and files examined;
- scanner command and raw scanner counts before and after;
- confirmed defects versus intentional exceptions/false positives;
- each changed file and a short explanation of the behavior change;
- unresolved findings and why they remain;
- build/test results;
- runtime window-size, DPI, theme, and accessibility results;
- explicit `PASS`, `FAIL`, `NOT TESTED`, or `NOT APPLICABLE` status for each
  verification area.

Use this compact summary:

| Metric | Before | After |
|---|---:|---:|
| Files scanned | N | N |
| Total findings | N | N |
| High | N | N |
| Medium | N | N |
| Low | N | N |
| Informational | N | N |

Keep scanner findings, confirmed defects, and runtime test failures as separate
metrics.

## Known scanner limitations

- XAML is parsed as XML, not compiled as WinUI XAML. A well-formed document can
  still contain invalid or unsupported XAML.
- C# scanning is heuristic, not Roslyn-based. The scanner masks common comments
  and string/character literals, but it is not a complete C# lexer/parser and
  cannot infer receiver types or control-flow behavior.
- C# numeric `Width`/`Height`/`FontSize` assignments are review candidates and
  may belong to non-UI objects.
- Only plain numeric values are checked. Computed values, bindings, dynamic
  resources, styles resolved across dictionaries, and runtime calculations
  require manual inspection.
- The scanner does not prove a page reflows correctly, that event handlers
  respond to display changes, or that a color has adequate contrast.
- Baseline fingerprints exclude line number but include file/rule/source
  identity. File renames and meaningful source edits can produce new findings.

## Authoritative references

Use these Microsoft references when verifying API behavior and current XAML
recommendations:

- [WinUI 3 migration guidance: DisplayInformation.GetForCurrentView and
  XamlRoot.RasterizationScale](https://learn.microsoft.com/windows/apps/windows-app-sdk/migrate-to-windows-app-sdk/guides/winui3)
- [WinRT APIs not supported in desktop apps](https://learn.microsoft.com/windows/apps/desktop/modernize/winrt-api-desktop-app-support)
- [Responsive layouts with XAML](https://learn.microsoft.com/windows/apps/develop/ui/layouts-with-xaml)
- [Contrast themes](https://learn.microsoft.com/windows/apps/design/accessibility/high-contrast-themes)
- [XAML styles and theme resources](https://learn.microsoft.com/windows/apps/design/style/xaml-styles)

When a project targets an older Windows App SDK, check API availability and
behavior against that target version before recommending an API change.
