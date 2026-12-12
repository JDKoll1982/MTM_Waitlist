---
name: winui3-scaling-policy
description: "Apply verified WinUI 3 guidance for effective-pixel layout, responsive resizing, per-monitor DPI, accessible text, themes, navigation, tables, dialogs, scrolling, and globalization. Use when creating, reviewing, or changing WinUI 3 XAML, windowing, or UI behavior."
---

# WinUI 3 scaling, DPI, and responsive-layout policy

Apply this skill when creating, reviewing, debugging, or refactoring WinUI 3 layout and windowing code. It is a design and engineering policy, not a rule to mechanically eliminate every fixed value.

For non-trivial work, read [`references/rules.md`](./references/rules.md) before making recommendations or editing code. Read the relevant sections again when a task crosses multiple topics.

## Authority and decision order

Resolve conflicts in this order:

1. The repository's actual target framework, Windows App SDK / WinUI version, supported Windows versions, and application architecture.
2. Verified APIs and behavior documented for those versions.
3. Explicit product requirements and the repository's established design system.
4. The defaults and recommendations in `references/rules.md`.

Never assume that a UWP API, an API from a newer Windows App SDK, a toolkit control, or a resource key is available in the current project. Verify it against the installed SDK, reference assemblies, package versions, or current Microsoft Learn documentation.

## Non-negotiable engineering principles

- Design XAML layout in **effective pixels (epx)**. Convert to physical pixels only at a genuine interop, raster, or native-window boundary.
- Design for the **available app-window/content size**, not the monitor's advertised resolution.
- Content must remain usable as the window changes size. Prefer reflow, wrapping, adaptive states, and scrolling over scaling the entire UI as one bitmap.
- Use the Windows **4-epx layout grid** as the default for ordinary sizes, positions, margins, and padding. Text sizes are explicitly exempt; hairlines, borders, icon alignment, and other justified optical exceptions may also be intentional.
- Use shared semantic design resources. Use `ThemeResource` for values that must update with the active theme; use `StaticResource` where a value is intentionally not theme-dependent. Do not scatter unexplained literal colors through page markup.
- Use shared typography tokens/styles where the project has them. Do not impose a named style resource unless it exists in the app or the installed framework.
- Preserve Windows text scaling and accessibility behavior. Do not shrink fonts to force text into a fixed control.
- Treat fixed dimensions, color literals, custom title bars, custom DPI code, and compact layouts as **contextual decisions**, not automatic defects.
- Do not claim runtime DPI, theme, or resize verification based only on source inspection or a successful build.

## Workflow

### 1. Establish the actual project context

Before advising or editing:

- Inspect `.csproj`, `Directory.Build.*`, `global.json`, package references, Windows App SDK version, target framework, and supported OS versions.
- Identify whether the app is packaged or unpackaged, single-window or multi-window, and whether it uses native HWND interop, custom rendering, WebView, DirectX, Win2D, or third-party controls.
- Inspect the current theme dictionaries, shared styles, typography resources, page shells, reusable controls, window creation, and navigation.
- Identify project-specific breakpoints, spacing tokens, minimum window constraints, and supported touch/tablet/portrait scenarios.
- Check whether the documented control/API belongs to WinUI 3 (`Microsoft.UI.Xaml`) or UWP (`Windows.UI.Xaml`).

### 2. Load and classify the rules

Read `references/rules.md`. Treat each item as one of:

- **Platform behavior:** documented framework or Windows behavior.
- **Design default:** a recommended starting point that may be changed for the product.
- **Conditional requirement:** applies only when the app supports the related feature or environment.
- **Implementation option:** one supported way to solve a problem, not the only way.

Do not convert a design default into a universal technical requirement.

### 3. Audit the layout in context

For each relevant page, reusable control, or window:

- Trace the parent layout and available size; do not review an isolated `Width`, `Height`, or `Margin` without its container.
- Check narrow, medium, and wide **window** widths. Windows guidance commonly uses 640 / 1008 epx breakpoints, but choose breakpoints from the page's actual content needs.
- Check content with longer localized strings, larger system text, and realistic data.
- Check controls that have fixed dimensions, clipped text, hidden columns, nested scroll viewers, custom rendering, or cached raster assets.
- Check both light/dark theme behavior and High Contrast when the app uses custom brushes or templates.
- Check keyboard and touch interaction where the app supports those input modes.

### 4. Report findings with evidence

For each finding, provide:

- File and line/control name.
- The observed implementation and relevant parent/container context.
- Whether it is a platform issue, design-system inconsistency, accessibility problem, or runtime behavior risk.
- Impact and severity.
- A concrete recommendation compatible with the project's SDK.
- Whether it is safe to automate or needs product-owner input.

Suggested severity:

| Severity | Meaning |
|---|---|
| Critical | A core workflow fails, the window becomes unusable, or the app has a reproducible serious runtime defect. |
| High | Content is inaccessible, clipped, overlapping, or materially broken at a supported window/DPI/text-scale setting. |
| Medium | A likely layout, theme, keyboard, or responsive defect that affects usability but has a workaround. |
| Low | A consistency or maintainability issue with limited user impact. |
| Informational | A design choice to verify, an intentional exception, or an optional enhancement. |

A scanner hit is a lead, not a verdict. Confirm it in the XAML/C# context.

### 5. Make changes safely

- Preserve existing names, bindings, commands, event handlers, navigation behavior, and public interfaces unless the requested fix requires a change.
- Prefer shared resources or shared controls when they remove genuine duplication; do not create an abstraction for a single isolated value without a reason.
- Do not blanket-replace fixed dimensions with `Auto` or `*`, all `StaticResource` with `ThemeResource`, or all colors with one system brush.
- Do not add a third-party dependency to fill a perceived framework gap. First verify whether WinUI 3 or the installed Windows App SDK already provides the needed behavior.
- For cross-page or architecture-wide changes, present a scoped plan and obtain approval using the available `askUser` workflow before applying each proposed change. If that tool is unavailable, clearly separate recommendations from edits and do not imply approval.
- Do not modify generated files unless the project explicitly requires it.

### 6. Verify honestly

Keep verification layers separate:

1. **Static/source review:** XAML, C#, resources, and project settings inspected.
2. **Build:** actual build command and result.
3. **Automated tests:** tests actually run.
4. **Runtime resize testing:** actual app window sizes and observed results.
5. **DPI testing:** actual monitors/scales and move-between-monitor behavior.
6. **Accessibility/theme testing:** actual text-scale, High Contrast, keyboard, and animation behavior.

Use `NOT TESTED` for anything not performed. A DPI report script reports the configured monitor scale; it does not test the app's rendering.

## Companion checks

Run the display report from the skill directory:

```powershell
pwsh -NoProfile -File .github\skills\winui3-scaling-policy\scripts\dpi-report.ps1
```

Optional: if the companion source scanner is installed, run it too:

```powershell
pwsh -NoProfile -File .github\skills\winui3-scaling-audit\scripts\audit-scaling.ps1 -Path .
```

The scanner's findings must be reviewed contextually. Do not state that it ran if the companion skill is absent or the command failed.

If Windows marks a downloaded script as blocked, inspect the script first and, where permitted by local policy, remove the download mark from that specific file:

```powershell
Unblock-File -LiteralPath ".github\skills\winui3-scaling-policy\scripts\dpi-report.ps1"
```

Do not weaken machine-wide execution policy to run this helper. If `AllSigned`, `MachinePolicy`, or `UserPolicy` requires signing, follow the organization's signing process.

## Completion standard

A result is complete only when recommendations are version-checked, exceptions are explained, changes preserve the existing app behavior, and all verification claims accurately describe what was tested.

The goal is a WinUI 3 interface that remains legible, sharp, navigable, and usable across supported window sizes, monitor scales, themes, input modes, and accessibility settings—not a mechanically uniform set of XAML values.
