# WinUI 3 windowing rules — implementation reference

**Last reviewed:** 2026-12-11  
**Scope:** WinUI 3 desktop applications using the Windows App SDK.  
**Rule:** Treat this as a decision guide, not a blanket mandate to customize every window.

---

## 1. Establish the API and version boundary first

Inspect the actual project references before writing code:

- `Microsoft.WindowsAppSDK` / `Microsoft.WindowsAppSDK` package version.
- `Microsoft.Windows.SDK.BuildTools` and target framework / target platform version.
- `UseWinUI`, packaging model, architecture, and minimum Windows version.
- Whether the project consumes stable, preview, or experimental packages.

The current Windows App SDK has multiple release channels. A feature found in current documentation may be absent from an older project or marked experimental. Compile-time availability and OS/runtime availability are separate questions.

### Important version milestones

| Capability | Availability / guidance |
|---|---|
| `Window.AppWindow` | Use when present in the project's Windows App SDK surface. If targeting older SDKs, obtain the `AppWindow` through HWND/`WindowId` interop. |
| `OverlappedPresenter.PreferredMinimumWidth/Height` and `PreferredMaximumWidth/Height` | Added in Windows App SDK 1.7. Prefer these APIs for supported projects. |
| WinUI `TitleBar` control | Added in Windows App SDK 1.7. Prefer it over hand-built title-bar plumbing when it meets the design. |
| `AppWindow.PersistedStateId` and associated placement save/restore APIs | Experimental in the current API documentation; do not assume they are production-ready merely because they appear in IntelliSense or preview documentation. |
| `Window.PlacementId` | Announced in the Windows App SDK 2.7.1 experimental channel on 2026-12-01. Experimental only at this review date; do not make it the stable production persistence strategy. |

Current stable Windows App SDK release information changes. Recheck the official release-channel and release-note pages when upgrading packages or making version-specific claims.

## 2. Understand the two coordinate systems

WinUI windowing code commonly crosses two coordinate systems:

| API surface | Coordinate system | Use |
|---|---|---|
| XAML `Window.Bounds`, `Window.SizeChanged`, XAML layout | Effective pixels (epx) | Layout, visual states, breakpoints, and UI composition. |
| `AppWindow.Position`, `AppWindow.Size`, `AppWindow.Resize`, `AppWindow.Move`, Win32 window messages | Win32 window/screen coordinates (device pixels) | Moving/resizing top-level windows and native window constraints. |

Do not pass an epx value directly into an `AppWindow` or Win32 integer field. When converting, use the current window's rasterization scale (for example, from an attached element's `XamlRoot.RasterizationScale`) and account for whether the measurement is for the client area or the outer window frame.

`AppWindow.Size` describes the window size in screen coordinates. `AppWindow.ClientSize` describes the client area. Do not treat them as interchangeable.

Avoid caching a scale value indefinitely. A window can move to a monitor with a different scale. Re-evaluate the scale when the window's XAML root/environment changes and verify the behavior on real monitors.

## 3. Initial size and ordinary resizing

Use `AppWindow.Resize` or `ResizeClient` only when an intentional initial or programmatic size is needed. `Resize` targets the overall window size; `ResizeClient` targets the client area. These APIs use screen/device coordinates, not XAML epx.

For ordinary user-resizable windows:

- Keep the standard overlapped presenter unless a specific product requirement says otherwise.
- Keep native resize borders, maximize/restore, minimize, and Snap affordances available when they are useful.
- Make the XAML content adapt to `Window.Bounds` / `Window.SizeChanged` in epx.
- Use `AppWindow.Changed` for window-level position, size, visibility, z-order, or presenter changes; use XAML `Window.SizeChanged` for XAML responsive layout.
- Do not force a resize from `SizeChanged` to simulate a minimum size. That causes resize loops, jitter, and poor user control.

Do not set a fixed initial window size purely because one test monitor has a particular resolution. Pick a useful default based on the app's content, current work area, and user expectations; allow reflow and resizing.

## 4. Minimum and maximum window size

### Preferred implementation: Windows App SDK 1.7+

Windows App SDK 1.7 introduced these `OverlappedPresenter` properties:

- `PreferredMinimumWidth`
- `PreferredMinimumHeight`
- `PreferredMaximumWidth`
- `PreferredMaximumHeight`

Use them when the target SDK exposes them and the window uses an `OverlappedPresenter`.

Example shape (the assigned values must already be in the coordinate units expected by the presenter):

```csharp
if (AppWindow.Presenter is OverlappedPresenter presenter)
{
    presenter.PreferredMinimumWidth = minimumWindowWidthInScreenPixels;
    presenter.PreferredMinimumHeight = minimumWindowHeightInScreenPixels;

    // Set maximums only when the product genuinely needs them.
    // presenter.PreferredMaximumWidth = maximumWindowWidthInScreenPixels;
}
```

The values are integer windowing dimensions, not XAML layout dimensions. Derive them from the minimum usable client area and the current display scale; account for non-client frame/title-bar dimensions where relevant. Confirm the result by checking `Window.Bounds` and the rendered client area at multiple DPI scales. Do not copy an epx number into these properties without conversion and validation.

Apply these constraints to the correct presenter. A fullscreen or compact-overlay window has different behavior from a normal overlapped window. Do not cast blindly; check the presenter's kind/type.

### Compatibility fallback: SDK versions before 1.7

If the target SDK lacks the preferred min/max properties and the requirement is real, consider handling `WM_GETMINMAXINFO` through a correctly installed Win32 subclass/message hook.

`WM_GETMINMAXINFO` is a Win32 message that allows a window to override minimum/maximum tracking sizes. It is a native interop fallback, not the first choice for current WinUI 3 projects.

A safe implementation must:

- Keep the callback delegate alive for the lifetime of the subclass.
- Chain unhandled messages through the correct default subclass procedure.
- Remove the subclass and release resources when the owning window closes.
- Respect the actual HWND, presenter state, and window styles.
- Supply values in the message's native coordinate units, not epx.
- Convert minimum usable client dimensions to an outer tracking size, including non-client frame dimensions.
- Account for per-monitor scale and re-evaluate when the window changes monitors.
- Coexist with any existing app-level HWND message hooks; never install duplicate competing window procedures.

Do not paste a generic P/Invoke hook into a project without inspecting the existing HWND/interoperability architecture and validating the struct layout and callback lifetime.

### Choose a minimum from the UI, not a slogan

There is no universal 500 epx minimum that every desktop window must use. Derive the minimum from:

- The smallest usable form/table/editor layout.
- Required command and navigation access.
- Whether optional panes can collapse or move into a flyout.
- Whether a table can scroll horizontally or hide optional columns.
- The app's supported monitor/work-area sizes and Snap configurations.

A window-level minimum is a last boundary. Prefer responsive UI that remains usable at smaller widths before enforcing a hard minimum. Do not set the minimum so high that users cannot place the app in a useful Snap layout.

## 5. Snap layouts and narrow-window behavior

Snap is a Windows shell feature, not a layout API. Do not claim that setting the minimum width to 500 epx "enables" Snap layouts or guarantees a particular Snap slot.

To cooperate with Snap:

- Keep resize/maximize behavior enabled for ordinary main windows unless there is a documented product reason not to.
- Test the app in the Snap layouts actually offered by the test machine and monitor configuration.
- Make the app's XAML reflow at the resulting window widths.
- Use `Window.Bounds.Width` in epx or adaptive visual states for UI breakpoints.
- Collapse navigation, reflow toolbars, reduce simultaneous columns, and allow deliberate table scrolling instead of making the whole UI microscopic.
- Make the minimum window size consistent with the narrowest layout that is still usable.
- Test unsnap, restore, maximize, and moving snapped windows between monitors.

Do not rely on a fixed 500 epx number as a Windows 11 Snap requirement. Snap layouts and available arrangements vary by Windows version, display geometry, and system settings.

## 6. Fullscreen and compact overlay

Use `AppWindow.SetPresenter` for fullscreen or compact-overlay presentation. XAML `Window` alone does not expose all presenter modes.

Example:

```csharp
// Enter fullscreen.
AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);

// Return to a normal overlapped window.
AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
```

Fullscreen is not the same as maximized. In fullscreen, system title-bar and caption controls are hidden and system UI behavior differs. Provide an obvious, keyboard-accessible way to exit fullscreen; do not trap the user.

When presenter state changes, handle `AppWindow.Changed` and inspect `DidPresenterChange` when the UI must show/hide custom title-bar content or adjust mode-specific controls. Do not assume a custom title bar remains visible in fullscreen.

Use `CompactOverlayPresenter` only for a genuine picture-in-picture/always-on-top scenario. Do not use it as a generic small-window mode.

If the app supports toggling fullscreen, remember the previous ordinary state when appropriate and restore the intended overlapped/maximized state when leaving fullscreen. Do not save fullscreen geometry as the normal restored bounds unless that is an explicit product behavior.

## 7. Window placement persistence

### Stable production strategy

Persist placement per logical window when it improves the user's workflow. Do not persist every transient dialog, popup, or short-lived tool window by default.

For stable SDK builds, implement and test app-managed persistence unless the target SDK documents a supported stable built-in mechanism. Store, as appropriate:

- A stable logical window key (for example, `Main`, `Settings`, `Report:<document-id>`), not the ephemeral `WindowId` alone.
- Restored/normal outer bounds or client size, using a clearly documented coordinate strategy.
- Whether the window was maximized (separate from its normal/restored bounds).
- Optional monitor identity or placement metadata if needed for reliable restoration.
- A schema/version marker so stored values can be migrated safely.

Recommended behavior:

1. On launch, load saved state for that logical window.
2. Validate the saved size against the current display work area and the app's current minimum size.
3. If the saved monitor no longer exists, choose the nearest/primary suitable `DisplayArea`.
4. Clamp or move the window so a useful portion of it (including its title bar) is visible on a current work area.
5. Apply the normal/restored size and position.
6. Restore maximized state separately after the normal bounds are established.
7. If there is no valid saved state, choose a sensible default location and size.

Save only meaningful state changes. `AppWindow.Changed` can fire for multiple kinds of window changes; filter the relevant flags and debounce writes rather than writing settings on every notification. Capture the normal bounds before or while maximized/minimized as appropriate; do not replace normal geometry with the maximized screen rectangle.

For multiple instances of the same window role, decide whether their placements should share a role-level setting or have distinct document/session keys. Do not have two live windows overwrite each other's state accidentally.

### Experimental APIs

At the 2026-12-11 review date, the newer `Window.PlacementId` placement persistence feature appears in the Windows App SDK 2.7.1 experimental channel, not the 2.7.0 stable channel. `Microsoft.UI.Windowing.AppWindow` placement-persistence members shown by current API reference pages are marked experimental. Do not adopt them in a stable production app without confirming their status in the exact package's release channel and API metadata.

If the project explicitly chooses an experimental SDK, isolate the experimental persistence code behind a small abstraction and document the fallback/migration path. Never make the rest of window creation depend on an experimental API.

## 8. Multi-window lifecycle

Use one `Window` instance per real top-level WinUI window. Keep strong references while each window is open; track instances by `WindowId` when other components need to resolve them.

- Add new windows to the central registry after creation.
- Remove them on `Window.Closed` and release event subscriptions/resources.
- Get the current window from a visual element's `XamlRoot.ContentIslandEnvironment.AppWindowId` when that is the supported approach for the target SDK; do not assume a page constructor has an attached `XamlRoot`.
- Use the actual hosting window when showing dialogs or initializing window-bound APIs.
- Keep per-window state separate, including placement, title, active document, and custom title-bar state.
- Do not close the main application merely because a secondary window closes unless that is the app's intended lifetime policy.
- Avoid capturing a stale window instance in static events or long-lived services.

WinUI 3 secondary windows created in the normal XAML multi-window model share the app's UI thread. Do not assume each `Window` owns an independent XAML dispatcher.

## 9. Title-bar decision matrix

Choose among three levels; do not jump straight to full customization.

| Choice | Prefer when | Responsibility |
|---|---|---|
| Standard system title bar | Default for most main, settings, utility, and dialog windows | Windows supplies title, icon/system menu, caption controls, drag behavior, and standard resizing affordances. |
| Simple system title-bar customization | Only title, icon, or supported colors need adjustment | Keep system ownership of title-bar layout, drag region, and caption controls. Check `AppWindowTitleBar.IsCustomizationSupported()` and OS behavior. |
| Full custom title bar | The product has a real need for integrated tabs, search, navigation, app-specific title content, or edge-to-edge material | App owns title-bar content and drag regions; system caption buttons remain. Reserve caption-button insets and preserve native behavior/accessibility. |

Do not prescribe custom title bars just because a window is modal, focused, or visually prominent. Modal dialogs are usually better implemented as `ContentDialog` or another appropriate dialog pattern, not by removing standard window chrome.

### Standard title bar

Prefer the standard system title bar when custom content adds little value. It preserves familiar system interactions, window dragging/resizing behavior, icon/system menu behavior, and system caption controls.

Set a meaningful `Window.Title`. Do not create redundant app identity elements in the page body when the system title bar already communicates the app identity.

### Simple customization

For title/icon/color adjustments, use `Window.AppWindow.TitleBar` where available. Check `AppWindowTitleBar.IsCustomizationSupported()` before using customization APIs. Some title-bar color customization is not supported on all Windows versions; verify fallback behavior. Do not rely on color alone to convey state, and ensure active/inactive window states remain clear.

### Full customization

For a custom XAML title bar:

```csharp
public MainWindow()
{
    InitializeComponent();

    ExtendsContentIntoTitleBar = true;
    SetTitleBar(AppTitleBar);
}
```

`ExtendsContentIntoTitleBar` must be set in code, not in XAML. Starting with Windows App SDK 1.7, prefer the WinUI `TitleBar` control when its built-in behavior fits the app.

If using a hand-built title bar:

- Keep system caption controls; do not draw duplicate minimize/maximize/close buttons unless there is a compelling and fully tested need.
- Reserve space for caption controls using `AppWindowTitleBar.LeftInset` and `RightInset`, accounting for RTL layout.
- Convert inset dimensions into XAML epx using the current rasterization scale.
- Recalculate layout when title-bar layout metrics change and when the title-bar element changes size.
- Ensure controls in the title bar remain interactive and are not accidentally marked as draggable.
- Provide an obvious draggable region with enough width for touch/mouse use.
- Preserve keyboard navigation, UI Automation names, focus visuals, high contrast, light/dark themes, and RTL behavior.
- Handle active/inactive visual states.
- Re-evaluate title-bar visibility when switching between overlapped, fullscreen, and compact-overlay presenters.

Do not place interactive buttons, text inputs, or menus in a drag region. Verify hit testing, caption buttons, system menu, double-click maximize/restore behavior, and dragging on the actual OS versions supported.

## 10. DPI and monitor behavior

WinUI 3 desktop windows are designed to participate in Windows per-monitor DPI behavior. Normal XAML layout is expressed in epx. Do not add `SetProcessDpiAwareness`, force a thread DPI context, or handle `WM_DPICHANGED` by default; such changes can conflict with the framework's own windowing behavior.

When using `AppWindow`, Win32, or custom title-bar APIs, convert between epx and device-pixel coordinates deliberately. Recompute scale-sensitive values when the window moves to another monitor or its XAML root reports an environment change.

Test:

- A window moved between monitors with different scaling.
- Live Windows display-scale changes where supported.
- Different monitor resolutions and taskbar/work-area arrangements.
- Custom title-bar caption insets after monitor transitions.
- Min/max size constraints after DPI changes.
- Saved placement restored after a monitor is disconnected or rearranged.

Do not claim per-monitor correctness based only on seeing the app at 100% scaling on one monitor.

## 11. Initial placement and display work areas

Use `DisplayArea` and the window's actual monitor association when choosing or restoring screen position. Prefer the display work area (which excludes reserved system areas such as taskbars) for normal placement.

Do not assume the primary display is always the desired display. When restoring saved coordinates:

- Check that the saved rectangle intersects a current display work area sufficiently to be discoverable.
- If not, choose the nearest or primary display and clamp/reposition the window.
- Keep the title bar reachable so the user can move the window.
- Avoid placing a window partly or wholly behind the taskbar or off-screen.
- Respect negative screen coordinates in multi-monitor layouts; monitors can be left of or above the primary display.

Do not use a fixed screen coordinate without accounting for multi-monitor geometry.

## 12. Verification checklist

### Source/API checks

- [ ] The actual Windows App SDK version and target OS are recorded.
- [ ] APIs used are present in that version and are not accidentally experimental.
- [ ] The `Window`/`AppWindow` association is correct for each window.
- [ ] XAML epx and AppWindow/Win32 screen coordinates are not mixed.
- [ ] Min/max constraints use `OverlappedPresenter` properties when available.
- [ ] Older-SDK native hooks are necessary, unique, chained, and cleaned up.
- [ ] Window references and event subscriptions are released on close.

### Runtime window behavior

- [ ] Initial window placement is visible and useful.
- [ ] User resizing works without jitter or forced size loops.
- [ ] Minimum/maximum limits work at supported DPI settings.
- [ ] Maximize, restore, minimize, and Snap layouts work as intended.
- [ ] Fullscreen can be entered and exited without trapping the user.
- [ ] Compact overlay is used only for an appropriate scenario.
- [ ] Secondary windows open, activate, close, and clean up correctly.

### Persistence and monitor changes

- [ ] Each logical window restores the correct state.
- [ ] Maximized state is separate from normal/restored bounds.
- [ ] Disconnected monitors do not strand windows off-screen.
- [ ] Negative monitor coordinates are handled.
- [ ] Display-scale changes do not leave stale geometry or title-bar calculations.
- [ ] Multiple instances do not overwrite one another's saved state unexpectedly.

### Title bar

- [ ] System menu and caption buttons work.
- [ ] Custom drag regions work and do not block controls.
- [ ] Caption-button insets are respected in LTR and RTL.
- [ ] Active/inactive states are distinguishable.
- [ ] Keyboard navigation, UI Automation, touch, and high contrast remain usable.
- [ ] Fullscreen/compact-overlay transitions do not leave stale title-bar UI visible.

## 13. Reporting format

For every finding, include:

- Window name/type and file path/line.
- Current API and Windows App SDK version.
- Actual behavior or risk (not just a rule name).
- Relevant coordinate system and units.
- Severity: Critical / High / Medium / Low / Informational.
- Recommended fix and whether it requires native interop.
- API availability/version caveat.
- Runtime scenarios required to verify the fix.

Final summary must distinguish:

- Source review completed.
- API/version compatibility checked.
- Build completed/failed/not run.
- Automated tests passed/failed/not run.
- Manual resize, Snap, DPI, fullscreen, persistence, multi-window, and title-bar tests passed/failed/not run.

---

## Official references

- [Windowing overview for WinUI 3 and Windows App SDK](https://learn.microsoft.com/en-us/windows/apps/develop/ui/windowing-overview)
- [Manage app windows](https://learn.microsoft.com/en-us/windows/apps/develop/ui/manage-app-windows)
- [Window.SizeChanged and minimum/maximum window size](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.window.sizechanged?view=windows-app-sdk-1.8)
- [OverlappedPresenter](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.overlappedpresenter?view=windows-app-sdk-1.8)
- [Windows App SDK 1.7 release notes](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-notes/windows-app-sdk-1-7)
- [Title bar customization](https://learn.microsoft.com/en-us/windows/apps/develop/title-bar)
- [Title bar design](https://learn.microsoft.com/en-us/windows/apps/design/basics/titlebar-design)
- [Show multiple windows for your app](https://learn.microsoft.com/en-us/windows/apps/develop/ui/multiple-windows)
- [WM_GETMINMAXINFO](https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-getminmaxinfo)
- [Windows App SDK release channels](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-channels)
- [Windows App SDK 2.7 experimental release notes](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-notes/windows-app-sdk-2-0)
