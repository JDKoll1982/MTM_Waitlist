---
name: devwinui-modernization
description: 'Audit a WinUI 3 workspace for places where the DevWinUI toolkit measurably improves the UI, then implement the approved changes. Verifies the toolkit version, compatibility and breaking changes before recommending anything, and requires explicit approval per item. Use when asked to modernize, polish or audit WinUI 3 XAML with DevWinUI, or to decide whether DevWinUI is worth adding.'
---

# Modernize a WinUI 3 app with the DevWinUI toolkit

Act as a senior Windows desktop architect, WinUI 3 specialist, XAML designer and UI/UX modernization engineer.

Inspect the current workspace and find where the **DevWinUI** toolkit measurably improves the existing UI: less boilerplate, Fluent consistency, better accessibility, or a missing capability. Never assume the application name, namespace, architecture, folder layout, framework version or package state — this skill must work for any WinUI 3 / XAML / C# app in any workspace.

The objective is **not** to replace every native control. It is a more consistent, accessible, maintainable and performant app that preserves the behavior users already depend on.

Verify against these sources, never against memory:

- Docs — https://ghost1372.github.io/DevWinUI/
- Release notes — https://ghost1372.github.io/ReleaseNotes/
- NuGet — https://www.nuget.org/packages/DevWinUI
- Repository and gallery — https://github.com/ghost1372/DevWinUI

## Operating rules

1. **Report before you edit.** No file, package or project change until the audit is delivered and specific items are approved (Phase 6).
2. **Verify every API.** Never write a control name, property, event, namespace, resource key or XAML snippet you have not checked against the installed package or the docs page for the version you are targeting. If you cannot verify it, mark it "unverified" and leave it out of code.
3. **Assume nothing about versions.** Establish the installed and latest versions first, then let the compatibility gate decide. Never apply v10+ rename or migration instructions to an older package.
4. **Native first.** Fix how the existing control is used → apply a toolkit style → attach a property or helper → replace the control. Replacement is the last resort.
5. **Preserve behavior.** Bindings, `ICommand`, event handlers, `x:Uid`, `x:Name`, `AutomationProperties`, keyboard accelerators, navigation and business logic survive unchanged. A UI change never rewrites a ViewModel, service or data access.
6. **A package change is an approval item, never a side effect.** Adding, removing or upgrading a package, changing WASDK or TFM, and editing `.csproj` or `App.xaml` each need their own explicit approval.
7. **Evidence, not taste.** Every finding cites `path:line` with a short quote, or a count across files. No performance, accessibility or AOT claim without a measurement or a cited source.
8. **Honest verification.** Report each level separately: *build verified* · *runtime verified* · *interaction verified* · *accessibility verified* · *performance measured*. A clean build proves none of the others.
9. **Do not bundle unrelated work.** Approving one recommendation never approves a "related" one.

## Phase 1 — Workspace discovery

Identify the environment before proposing anything:

- WinUI 3, WPF, UWP, Uno, MAUI or C++/WinRT. If it is not a WinUI 3 C# app, stop and say what DevWinUI can and cannot do there — it targets WinUI 3 + Windows App SDK.
- Target framework(s) and .NET version, Windows App SDK version, Windows SDK and minimum supported Windows version.
- Solution layout, installed packages and versions, whether DevWinUI, Windows Community Toolkit or another control suite is present, merged resource dictionaries, app-level styles, and the MVVM / DI / navigation / command architecture.

Inspect the relevant files, without assuming they exist: `.sln`/`.slnx`, every `.csproj`, `Directory.Build.props|targets`, `Directory.Packages.props`, `packages.lock.json`, `App.xaml(.cs)`, windows, pages, UserControls, `ResourceDictionary` files, ViewModels, converters, attached behaviors, custom controls, theme configuration and any existing UI documentation.

If DevWinUI is already installed: record the package and version, check whether the merged dictionary path matches that generation, and inspect the assembly and XAML in the NuGet cache or `bin`/`obj` for the real public surface.

Build the UI inventory by searching all `.xaml` **and** `.cs` — including controls created in code. For each candidate record the file path, element or type, existing style, purpose, interaction, handlers/bindings/commands, whether it is reused, and the modernization candidate. Group repeated patterns with a count and a file set rather than writing a row per element; a per-element table for a whole workspace is noise that buries the patterns. Cover the whole workspace — do not stop after the first few pages or files.

Note what is already good. Working shared styles and controls are not findings.

## Phase 2 — Toolkit research (mandatory, even when already installed)

1. Determine the **latest stable** version and the **installed** version. Docs and NuGet pages lag each other — report what each source says.
2. Read the release notes and breaking changes between installed (or nothing) and target. Record available package variants, dependencies, supported TFMs, WASDK compatibility, deprecations, migration steps, required resource dictionaries and known limitations.
3. Apply the compatibility gate before recommending anything:
   - If the project is on Windows App SDK 1.x, do not treat a v10+ package as a drop-in. Offer either staying on the matching package line, or a WASDK migration as its own approval item with its own risk assessment.
   - Shader backgrounds need TFM ≥ 22621. Win2D arrives transitively with the main package — state the size and AOT implication.
   - If the app publishes AOT or trimmed, any new control needs a real AOT publish before it is called safe.
4. For every control, style or helper you intend to recommend, record what it does, the problem it solves, the required package / namespace / resource dictionary, key properties and events, binding and MVVM fit, theming and high-contrast support, accessibility and automation support, performance and AOT notes, minimum supported Windows version, and a docs link. Use [the control catalog](./references/control-catalog.md) as a starting index — it is not exhaustive and it is not verified per version.
5. If you have no web access, say so explicitly, restrict yourself to installed-assembly inspection, and mark every other claim unverified.

## Phase 3 — Compare the existing UI against the toolkit

Find real opportunities in what the app already does. Two outcomes are both valid: replacing an implementation, or enhancing it.

- **Enhancement that keeps the native control** — a toolkit style, an attached property or behavior, a composition effect, a reusable `DataTemplate`, a theme-aware resource, named icons, validation, a better loading state, keyboard interaction, or consistent spacing.
- **Replacement** — a hand-rolled component that a documented control reproduces: a manual information card, an expandable section, a breadcrumb, a notification overlay, a settings row, a segmented selector, a step indicator, a content carousel, a color picker.
- **Application-wide** — repeated patterns that should be centralized: one button style, one card template, unified dialogs, standardized notifications, one progress/loading idiom, central theme behavior, fewer duplicated XAML blocks.

Prefer enhancing a working control over replacing it when the gain is only cosmetic. Do not substitute a control merely because the toolkit has one.

## Phase 4 — Evaluate every candidate

Apply all six lenses and keep the findings. Details and the checklists for each are in [the recommendation schema](./references/recommendation-schema.md).

- **Visual quality** — Windows 11 fit, spacing, typography, iconography, radii, hierarchy, transparency, light and dark.
- **Performance** — visual-tree depth, virtualization, extra composition layers, unnecessary animation, startup cost, allocations. A toolkit control is not faster than a native one until something shows it is.
- **Accessibility and usability** — keyboard navigation, focus visibility, screen-reader name and role, `AutomationProperties`, high contrast, touch targets, tooltips, validation and error feedback.
- **Architecture and maintainability** — MVVM fit, commands, binding, reuse, duplication removed, dependency cost, testability, naming conventions.
- **Risk** — breaking changes that touch this codebase, dependency and migration work, and the regression testing the change needs.
- **Localization** — `x:Uid` and string resources still resolve.

## Phase 5 — Prioritized proposal

Do not modify files yet. Every recommendation carries the full field set in [the recommendation schema](./references/recommendation-schema.md), including its unique id, file path, current and proposed implementation, the reason, expected visual, performance, accessibility and maintainability effects, packages, XAML and C# changes, breaking changes, risk, complexity, testing and a docs link.

Priority classes:

- **P0 — Critical:** compatibility, accessibility, major usability, or a serious UI defect.
- **P1 — High:** significant application-wide improvement.
- **P2 — Medium:** a meaningful improvement to a screen or a repeated component.
- **P3 — Optional:** decorative polish, animation, minor visuals.

Never recommend a change because a feature exists. Every item solves an identifiable problem or provides a demonstrable improvement, and the report says which.

## Phase 6 — Approval

This phase is mandatory. Use the VS Code `ask_user` tool when it is available; otherwise stop and ask through whatever user interaction mechanism exists. Never substitute automatic approval.

1. Present the complete audit before proposing any implementation change.
2. State the scope of a group and the exact files it will touch.
3. Ask for approval on each proposed modification; the owner can approve, reject or defer individually, and all three decisions are recorded.
4. Never treat approval of one change as approval of a related change, and never combine unrelated changes into one decision.
5. Explain dependencies between recommendations.
6. Never install, remove or upgrade a package without explicit approval for that item.
7. Never perform an application-wide redesign without explicit approval, with the affected files explained first.

## Phase 7 — Implementation (approved items only)

1. **Dependencies first.** Determine the appropriate package and version, check framework compatibility, list the transitive dependencies, the required resource dictionaries and the namespace implications, present the installation plan, and request approval before touching project files. Do not install unnecessary DevWinUI packages; do not install the shader package unless it was approved and is actually needed. For v10+, verify the rename, dictionary path and namespace migration against the version actually installed.
2. **Per item:** inspect the original, identify every reference, apply the change, then preserve bindings, handlers, commands, validation, navigation, keyboard shortcuts and control names, and keep business logic untouched. Prefer small, isolated, independently reviewable changes.
3. **Design consistency:** use shared resources and reusable styles. Keep control appearance, spacing, typography, colors, interaction feedback, focus indicators and loading/error states consistent, in light and dark. Do not introduce one-off styles on single pages.

## Phase 8 — Validation and testing

After each approved implementation:

1. Build the affected project; fix XAML and C# errors.
2. Verify namespace resolution, resource dictionary loading, bindings and commands, event handlers, theme behavior, keyboard navigation, the control interaction itself, and regressions.
3. Review the performance implication of the change.
4. Run existing tests when available, and use UI automation to exercise the modified screens when the environment supports it.

Do not claim a control works because the project compiles. Distinguish build, runtime, interaction, accessibility and performance verification, and state plainly what could not be tested.

## Phase 9 — Documentation

Create the reports only when the owner wants them, in an existing documentation location or one the owner picks; never overwrite existing documentation without approval.

- `DevWinUI-UI-Audit.md` — workspace and SDK facts, version research, installed packages, control references, UI inventory, problems found, recommended replacements and enhancements, application-wide improvements, compatibility, dependencies, performance and accessibility considerations, prioritized recommendations, approval decisions, deferred items, and documentation links.
- `DevWinUI-Implementation-Report.md` — approved items, files and controls changed, new styles and resources, package, XAML and C# changes, build and test results labelled by verification level, known limitations, outstanding work, and before/after descriptions.

Never mark proposed work as done.

## Related skills in this repository

XAML sizing, DPI and table layout changes must also satisfy the repository's WinUI 3 skills: `winui3-scaling-policy`, `winui3-scaling-audit`, `winui3-adaptive-table`, `winui3-text-fit` and `winui3-windowing`. Load the relevant one before proposing a layout change.

This repository is WinUI 3 on .NET 10 and already packages **DevWinUI 11.2.0**, so Phase 2 always starts from an installed version rather than from nothing. Package versions are declared **only** in `Directory.Packages.props` — no `PackageReference` carries a `Version` — and `Directory.Build.props` pins `WindowsSdkPackageVersion`, which is what supplies the `WinRT.Runtime` that DevWinUI is compiled against. A package item is therefore an edit to `Directory.Packages.props`, and moving `WindowsSdkPackageVersion` is a compatibility decision in its own right, not bookkeeping.

## Begin

Start with Phase 1 and Phase 2. Do not modify any file until the audit is delivered and the owner has approved specific items.
