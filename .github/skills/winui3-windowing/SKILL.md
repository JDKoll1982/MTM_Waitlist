---
name: winui3-windowing
description: "Design, implement, and review WinUI 3 desktop window behavior: initial size, minimum/maximum constraints, resizing, Snap layouts, fullscreen and compact-overlay presenters, per-window state restoration, multi-window lifecycle, DPI coordinate conversion, and standard or custom title bars. Use when changing Window/AppWindow setup, HWND interop, window creation, or title-bar behavior."
---

# WinUI 3 windowing engineering

Apply this skill when creating, configuring, reviewing, or refactoring WinUI 3 desktop windows. It covers the XAML `Window`, its associated `AppWindow`, presenter configuration, Win32 interop, persistence, and title-bar behavior.

The detailed decision rules, version matrix, implementation patterns, and verification checklist are in [references/windowing-rules.md](./references/windowing-rules.md). Read that reference before making windowing changes.

## Required workflow

1. **Inspect the project before choosing an API.** Read the `.csproj`, `Directory.Packages.props`, package references, target Windows versions, packaging model, and existing windowing helpers. Determine the exact Windows App SDK version and whether the app uses stable, preview, or experimental packages.
2. **Map the window architecture.** Identify every `Window` subclass, window factory, `AppWindow` access path, HWND hook, presenter, title-bar implementation, persistence service, and multi-window registry.
3. **Define the intended behavior.** Establish whether each window is a main, document, tool, settings, modal, transient, fullscreen, or compact-overlay window. Record expected initial size, minimum usable client size, resize/maximize behavior, restore behavior, ownership, and title-bar style.
4. **Use the highest-level supported API first.** Prefer `Window` and `AppWindow` APIs available in the project's actual SDK. Use Win32 interop only for a documented gap or a target SDK that lacks the required API.
5. **Preserve existing architecture.** Do not add a second window manager, duplicate HWND hooks, or parallel persistence system without first checking for an existing implementation. Preserve public APIs, names, navigation, bindings, and behavior unless a change is necessary.
6. **Implement with explicit coordinate handling.** Keep XAML layout in effective pixels (epx). Treat `AppWindow` and Win32 measurements as screen/device-coordinate values. Convert deliberately; never pass XAML epx directly into a Win32/AppWindow integer API without verifying the required units.
7. **Verify actual window behavior.** Build the project, test resize and presenter transitions, move windows across monitors, test display-scale changes, unplug/reconfigure displays where practical, and validate restored placement after restart.
8. **Report evidence honestly.** Separate source inspection, API/version verification, successful build, automated tests, and manual runtime checks. Never claim a monitor/DPI/Snap/fullscreen scenario passed unless it was actually exercised.

## Non-negotiables

- Do not state that WinUI 3 has no minimum-window-size API without checking the target Windows App SDK. `OverlappedPresenter.PreferredMinimumWidth`, `PreferredMinimumHeight`, `PreferredMaximumWidth`, and `PreferredMaximumHeight` were added in Windows App SDK 1.7.
- Do not use `Window.SizeChanged` to clamp a window after the user resizes it. Use presenter min/max constraints when available; use a carefully implemented `WM_GETMINMAXINFO` fallback only for older target SDKs.
- Do not treat **500 epx** as a Windows Snap-layout requirement. Derive the minimum from the actual content and supported display scenarios.
- Do not equate XAML effective pixels with `AppWindow` screen-coordinate units. XAML `Window.Bounds` uses epx; `AppWindow.Position` and `AppWindow.Size` use the Win32 window-coordinate system (device pixels).
- Do not add custom process DPI-awareness calls or custom `WM_DPICHANGED` handling by default. WinUI 3 already participates in Windows per-monitor DPI behavior; prove a specific native interop gap before adding DPI plumbing.
- Do not require custom title bars for modal or focused-workflow windows. Choose a title-bar style based on interaction, system affordances, branding, and accessibility requirements.
- Do not remove or recreate native caption buttons when the system can provide them. Custom title bars still retain system caption controls; reserve their area correctly.
- Do not save transient, minimized, fullscreen, or maximized bounds as though they were ordinary restored bounds. Persist the intended normal geometry and window state separately.
- Do not use experimental persistence APIs in production code unless the project explicitly opts into an experimental SDK and accepts its support risks.
- Do not claim that a successful build proves window placement, minimum size, DPI, title-bar dragging, or Snap behavior is correct.

## Decision gates

Before changing code, answer these questions from repository evidence:

- Which Windows App SDK version is actually referenced?
- Is `Window.AppWindow` available in the target API surface, or is HWND interop required?
- Is the window an ordinary overlapped window, a non-resizable tool window, a dialog, fullscreen, or compact overlay?
- What is the minimum **usable client area** required by the UI, and can the content reflow below that width?
- Are minimum/maximum dimensions being set in the correct coordinate system for the API?
- Does a stable built-in API cover the requirement, or is native interop genuinely necessary?
- Is placement persistence already implemented, and does it distinguish each logical window instance?
- Does a custom title bar provide a concrete benefit that justifies the extra drag-region, caption-inset, touch, RTL, theme, and accessibility work?

## Deliverables

For an audit, report:

- Windows App SDK version and relevant target OS versions.
- Windows discovered and their roles.
- Per-window title-bar and presenter decisions.
- Initial, minimum, and maximum size decisions, including coordinate units.
- Snap and narrow-window behavior.
- Persistence and multi-monitor restoration behavior.
- DPI and HWND interop risks.
- Confirmed defects, intentional exceptions, and recommended fixes.
- Build/runtime verification performed and scenarios not tested.

For implementation work, summarize changed files, API/version rationale, behavior preserved, tests run, and any manual checks still required.

## Reference

Always load [windowing-rules.md](./references/windowing-rules.md) before implementing window constraints, persistence, fullscreen, multi-window behavior, or custom title bars. It includes current API-version distinctions and code patterns.
