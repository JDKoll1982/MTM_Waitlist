# WinUI 3 scaling, DPI, and responsive-layout rules

These rules are intended for WinUI 3 / Windows App SDK desktop applications. They are portable guidance, not a substitute for checking the project's actual SDK version, target Windows versions, product requirements, or installed controls.

## How to interpret this document

Each rule is one of the following:

- **Platform behavior** — behavior supplied by WinUI 3 or Windows when used as documented.
- **Design default** — a sensible starting point, not a universal requirement.
- **Conditional** — relevant only when the application supports the feature or scenario.
- **Implementation option** — one approach that must be checked against the project's SDK.

Never treat a source-scanner hit or a numeric XAML value as proof of a defect.

---

## 1. Window size, resize, and window state

- **Platform/design principle:** Design against the app window's available width and height, not the physical monitor resolution. A restored window may occupy only part of a monitor.
- **Design default:** Content should reflow, wrap, collapse, or scroll as the window changes size. Do not scale the whole app window's content as one image to simulate responsiveness.
- Use `Grid` row/column sizing (`Auto`, `*`, and deliberate fixed tracks), `StackPanel`, `RelativePanel` where appropriate, `VisualStateManager`, and adaptive controls according to the content structure. Avoid stacking unnecessary layout panels.
- Establish a minimum window size only when the product genuinely cannot operate below it. The minimum is application-specific; **500 epx is not a universal Windows snap-layout requirement**.
- WinUI 3's `AppWindow`/presenter APIs do not provide a general declarative minimum client-size property. If native minimum tracking constraints are required, `WM_GETMINMAXINFO` is a Win32 implementation option. Convert the intended epx constraints to the correct native coordinate space for the window's current DPI, account for non-client frame dimensions, and preserve the existing window-procedure chain. Do not hardcode physical-pixel limits.
- Remember window size/position only when it benefits the product. Store state per window when multiple windows are supported. On restore, clamp bounds to the current monitor/work area so a window is not stranded on a disconnected display.
- Full-screen behavior is optional and should be a product decision. The Windows App SDK supports `AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen)`; verify availability against the installed SDK and provide a clear way to return to normal presentation.
- Do not assume desktop windows will always be landscape. Respond to the actual window dimensions; test portrait only when the app's supported hardware/use cases include it.
- Prefer the standard system title bar unless a custom title bar materially improves the app. When extending content into the title bar, preserve caption controls, drag regions, system menu behavior, keyboard access, and sufficient space for system-reserved areas. A modal window is not automatically a reason to use a custom edge-to-edge title bar.
- If the application supports live resizing, check that dialogs, flyouts, popups, and owned windows remain usable while the owner window changes size.

### Window-size breakpoints

Windows design guidance commonly uses these effective-width classes:

| Class | Available window width |
|---|---:|
| Small | 640 epx or less |
| Medium | 641–1007 epx |
| Large | 1008 epx or more |

These are useful starting points, not mandatory breakpoints for every page. A data-entry form, table, and navigation shell may need different transitions. Base the choice on the minimum space needed by the content.

---

## 2. Effective pixels, DPI, and physical pixels

- Define XAML layout in **effective pixels (epx)**. In XAML guidance, `px` values are interpreted in the effective-pixel layout coordinate system; the framework applies rasterization scaling for the display.
- Do not multiply ordinary XAML dimensions by the monitor scale factor. That double-scales the layout.
- Convert between epx and physical pixels only when crossing a real boundary such as native Win32 interop, bitmap/raster surfaces, pixel buffers, or APIs explicitly expressed in physical pixels.
- `XamlRoot.RasterizationScale` reports the number of raw pixels per XAML view pixel. Use the `XamlRoot` belonging to the element/window being measured, not a global cached scale.
- When application logic depends on `RasterizationScale`, listen to `XamlRoot.Changed` and re-read the current value after the event. Do not assume the event means only DPI changed; inspect the properties relevant to your calculation.
- WinUI 3/XAML handles its own layout rasterization behavior. Do not add duplicate `WM_DPICHANGED` handling or manually scale every control. Custom HWND child content, DirectX/Win2D surfaces, manually rasterized assets, and custom native drawing may require explicit DPI-aware handling.
- Do not cache monitor scale indefinitely. A window can move between monitors with different scale settings.
- The legacy UWP call `DisplayInformation.GetForCurrentView()` is not a valid WinUI 3 desktop replacement; it can throw because there is no UWP `CoreWindow` view. For XAML layout measurements, prefer the element's `XamlRoot.RasterizationScale`. For non-XAML native interop, choose the supported Windows DPI API that matches the HWND and target OS.
- Never infer that an app is per-monitor-DPI-correct merely because WinUI 3 is used. Inspect custom rendering/interop and test the running app on monitors with different scale factors.

### Scale test plateaus

Use the scale factors available on the actual Windows test devices. A useful test matrix includes 100%, 125%, 150%, 175%, 200%, 225%, 250%, 300%, 350%, and 400% where supported. Not every display offers every scale value. Testing one scale does not verify all scales.

---

## 3. Layout dimensions and the 4-epx grid

- Use the Windows 4-epx grid as the default for ordinary control dimensions, spacing, margins, padding, and layout positions. Multiples of four help align edges across common rasterization scale plateaus.
- The grid is not limited to the token sequence `4, 8, 12, 16, 24, 32, 40, 48`; other multiples of four (for example 20, 28, 36, 56) are still on-grid. Prefer named spacing tokens where the app defines them.
- Text size and text positioning are not required to follow the 4-epx grid.
- Hairline borders, one-pixel separators, icon glyph alignment, optical adjustments, and pixel-art/raster-specific surfaces may intentionally use non-grid values. Record the reason when a scanner flags them.
- A fixed `Width` or `Height` is not inherently a DPI defect. Fixed dimensions are appropriate for some icons, avatars, toolbar slots, compact affordances, and stable column widths.
- Review fixed dimensions in context: can the parent shrink? Can text grow? Does the child clip? Is a grid track constraining its content? Does the control need a minimum or maximum rather than a fixed size?
- Prefer `Auto` and star sizing for content and flexible regions. Use `MinWidth`/`MaxWidth` and `MinHeight`/`MaxHeight` only when they protect a real usability constraint.
- Avoid fixed heights around text-bearing controls unless wrapping and enlarged text have been tested. A fixed height on an icon-only surface may be intentional.
- Do not set width/height to `Auto` or `*` mechanically. A layout needs constraints; unbounded content or nested star-sized panels can create other problems.

---

## 4. Typography, text scaling, and localization

- Use the application's shared typography ramp when one exists. Verify that style keys such as `BodyTextBlockStyle` or `TitleTextBlockStyle` are actually defined by the app or installed framework before using them.
- Centralize the type roles and weights used repeatedly (page title, section heading, body, caption, metadata, table cell) instead of inventing slightly different values throughout the app.
- A literal `FontSize` is not automatically a scaling defect. Treat repeated one-off font sizes as a consistency/maintainability issue, and ensure controls still respond to Windows text scaling.
- Do not disable `IsTextScaleFactorEnabled` without a deliberate accessibility reason. WinUI text controls provide system text scaling; custom text renderers or custom graphics that must coordinate with text may need to observe `UISettings.TextScaleFactorChanged` and `TextScaleFactor`.
- The Windows text-scale setting can reach 225%. Do not assume every text size receives a uniform multiplier; follow the platform's text scaling behavior.
- Do not reduce `FontSize` in a measurement loop merely to make a button label fit. Prefer wrapping where appropriate, content-sized controls, a responsive/compact visual state, shorter visible labels with a full accessible name, or command overflow. Text shrinking can undermine user-selected text scaling.
- `Viewbox` is appropriate for graphics, logos, and some decorative content; do not use it as a blanket workaround that scales interactive text controls.
- Headings and explanatory text should wrap when there is room to do so. Avoid fixed-height containers that clip wrapped or enlarged text.
- `TextTrimming="CharacterEllipsis"` or `WordEllipsis` places the ellipsis at the end. WinUI `TextBlock` does not provide a built-in middle-ellipsis mode. For identifiers where both ends matter, use a small, tested formatter/helper only when the product requires it; retain the full value for copy, selection, automation, and details.
- `TextBlock.IsTextTrimmed` and `IsTextTrimmedChanged` are available in WinUI 3. Use them to show supplemental help only when trimming actually occurs. Do not make important information available only through mouse hover; retain keyboard/touch/accessibility paths.
- Two-line previews in cards/lists are a design option, not a universal rule. Do not silently discard information; make the full text available in a detail or reading view.
- Test longer localized strings and pseudolocalized text. Do not assume a fixed 30% translation expansion for every language. Prefer layouts that can grow, wrap, or scroll without overlap.

---

## 5. Color, theme, and contrast

- Use semantic brush/color resources for the app's roles (page background, surface, primary text, secondary text, accent, divider, error, warning, success).
- Use `{ThemeResource}` when a value must update in response to theme changes. `StaticResource` remains appropriate for values that are intentionally not theme-dependent; do not replace all static resources blindly.
- Avoid unexplained inline hex colors in page/control markup. Centralized palette values may be appropriate for brand identity, chart series, status indicators, illustrations, and theme dictionaries.
- `ThemeResource` alone does not guarantee correct High Contrast behavior for every custom brush. Provide/verify a `HighContrast` theme dictionary or appropriate system color resources for custom semantic brushes and templates.
- Preserve meaning without relying on color alone. Pair status colors with labels, icons, or other cues.
- Test runtime Light/Dark changes when the app follows the system theme. Test explicit app theme choices separately if the app has its own setting.
- Windows color filters are a system-wide accessibility feature; do not claim that app theme resources alone constitute color-filter support.
- Check foreground/background contrast and focus indicators for custom controls. Do not assume a color that looks acceptable in the default theme remains visible in High Contrast.

---

## 6. Accessibility, input, and keyboard navigation

- Keep standard WinUI controls' accessibility and input behavior unless there is a tested reason to replace it.
- Confirm that system text scaling remains enabled for text-bearing controls unless a specific exception is justified.
- Respect the OS animation preference. `UISettings.AnimationsEnabled` can be used by custom animation logic; standard controls may already adapt. Do not add custom motion that ignores the setting.
- Standard WinUI controls provide platform input affordances, but custom controls and custom hit targets still need adequate size, spacing, focus visuals, and accessible names.
- Verify the tab order with the actual running UI. Default tab navigation generally follows focusable elements in the XAML visual/control structure, but templates, conditional visibility, reparenting, and custom controls can make the result differ from visual order.
- Do not assign `TabIndex` values mechanically. Use it only when a deliberate focus order cannot be achieved by structuring the UI correctly.
- Keep `IsTabStop`, `IsEnabled`, and `Visibility` consistent with the intended keyboard experience. Provide visible focus indicators.
- Test keyboard-only operation, Shift+Tab, arrow-key behavior inside composite controls, Escape, Enter/Space activation, and focus restoration after dialogs close.
- Provide accessible names and automation properties for icon-only actions and meaningful custom elements.

---

## 7. NavigationView and adaptive navigation

- For a left navigation pane that should adapt automatically, use `PaneDisplayMode="Auto"` and tune `CompactModeThresholdWidth` / `ExpandedModeThresholdWidth` to the actual content.
- The Windows default responsive behavior is approximately:
  - 1008 epx and wider: expanded left pane.
  - 641–1007 epx: compact icon-only pane.
  - 640 epx and narrower: minimal menu-button mode.
- `PaneDisplayMode="Left"` explicitly requests an expanded left pane; it is not the adaptive `Auto` behavior. Do not expect the Auto thresholds to override an explicitly chosen fixed display mode.
- `LeftCompact` and `LeftMinimal` are valid deliberate choices when the app should keep one specific navigation presentation. The `Auto` recommendation is not universal.
- Keep access to navigation and search discoverable in compact/minimal states. Verify how custom `PaneHeader`, `AutoSuggestBox`, branding, and search elements behave at each threshold; do not assume custom pane content automatically stays visible.
- For list/details layouts, consider a single-pane navigation pattern at narrow widths, with a clear back action. Do not squeeze two content panes below their usable widths.
- Use `NavigationView` built-in selection/back affordances where appropriate, but implement actual navigation history and back handling.

Example using the documented adaptive model (adjust the thresholds to fit the application):

```xml
<NavigationView
    PaneDisplayMode="Auto"
    OpenPaneLength="272"
    CompactModeThresholdWidth="640"
    ExpandedModeThresholdWidth="1008">
    <!-- Navigation items and content -->
</NavigationView>
```

---

## 8. Forms, cards, and general layout composition

- Align labels and fields consistently; left-aligned labels are a design default for desktop forms, not a framework requirement.
- Let input fields stretch into available space, with sensible maximum widths where a very wide field harms readability.
- Side-by-side cards may share row height when visual alignment benefits the page; do not force equal heights if their content or interaction requires different sizing.
- Top-align extra vertical space for data-heavy pages. Center empty states or focused single-purpose dialogs when it improves comprehension.
- Maintain a deliberate reading and focus order as layout changes. Avoid visual-only reordering that leaves keyboard order confusing.
- Use responsive states to change layout structure when a simple proportional Grid cannot preserve usability.

---

## 9. Tables and data-heavy views

- Tables are a common, legitimate exception to a strict no-horizontal-scroll preference. Permit horizontal scrolling when columns cannot remain readable at the available width.
- Prefer an adaptive table behavior that uses available width, allows deliberate column sizing, and supports column visibility when the data set and user workflow justify it.
- Do not force every app to use one shared table control. Reuse a shared table component only when its behavior, accessibility, selection model, sorting, editing, and performance needs truly match across pages.
- Keep critical identifiers and actions visible at narrow widths where possible. Consider priority columns, row details, responsive column visibility, or a details pane before making every column equally important.
- Preserve keyboard navigation, selection, sort semantics, row/column headers, and accessible names when replacing a table/grid.
- Test realistic long values, nulls, large row counts, editing, selection, and window resizing.

---

## 10. Scrolling, virtualization, and live updates

- Choose a scrolling control and layout that match the content. Avoid unnecessary nested `ScrollViewer` instances and competing scroll axes.
- For long collections, use a control/layout that virtualizes item containers (for example, `ListView`, `GridView`, or `ItemsRepeater` with an appropriate virtualizing layout) where supported by the installed version.
- UI virtualization and data/incremental loading are different concerns. A virtualized list does not automatically guarantee that only visible records are fetched from the data source.
- Use incremental loading or paging when data volume/network/database cost requires it; measure before adding complexity.
- For live-updating lists, preserve the user's reading position where appropriate. WinUI `ScrollViewer`/`ScrollPresenter` implement scroll anchoring through `IScrollAnchorProvider`; use the supported anchor-candidate behavior and test the intended policy instead of implementing the interface yourself.
- If the user is intentionally following the newest item at the end of a chat/log, keep the view anchored to the end. If the user has scrolled away, do not repeatedly yank the viewport to the newest item.
- Avoid eagerly creating expensive visual trees for every row. Reuse containers, defer nonessential work, and profile with realistic data.
- A demo that compares virtualized and non-virtualized lists belongs in a sample/performance page, not as a production UI requirement.

---

## 11. Images, icons, and visual assets

- Provide suitable raster/vector assets for the sizes and densities the app actually ships. Avoid enlarging tiny raster icons to large UI sizes.
- Use `Stretch="Uniform"` when the full identity image/logo must remain visible without cropping.
- Use `Stretch="UniformToFill"` for thumbnails when cropping is acceptable and the focal content remains legible. Provide a way to view the full image when meaningful detail may be cropped.
- Avoid `UniformToFill` for labels, identity marks, or diagrams where cropping can remove meaning.
- Use vector assets or appropriately sized image assets for crisp scaling when practical. Check icon glyph alignment optically; the 4-epx grid is not a reason to make an icon look misaligned.

---

## 12. Motion and transitions

- Use subtle transitions only when they communicate a state or spatial change. Avoid animating every layout update.
- Respect `UISettings.AnimationsEnabled` in custom animation code and offer a non-animated equivalent where motion is meaningful.
- Do not delay essential actions or hide information behind animation.
- Test changes under the OS "turn off animations" preference and reduced-motion expectations. Do not claim full system reduce-motion integration solely because standard WinUI controls are used.

---

## 13. Toolbars, flyouts, and popups

- For `CommandBar`, order primary commands by importance and use dynamic overflow when appropriate. `IsDynamicOverflowEnabled` controls whether primary commands can move to the secondary overflow area as space shrinks; verify the actual behavior and defaults of the installed control version.
- Do not rely on a custom toolbar to overflow automatically. Implement and test its responsive behavior explicitly.
- Standard WinUI flyouts and context menus handle placement relative to their target and available screen space. Custom `Popup` or custom-positioned surfaces may need explicit repositioning when the window, target, or display bounds change.
- Ensure flyout content itself fits available bounds and remains keyboard/touch accessible.
- Test menus near all monitor edges and when the owner window is resized or moved.

---

## 14. Dialogs and long forms

- Prefer `ContentDialog` for standard modal interactions where its behavior fits the task. Set `XamlRoot` correctly when required by the app's window architecture.
- For tall dialog content, constrain the dialog to the available window area and make the content region scrollable. `ContentDialog` inherits sizing properties such as `MaxHeight` and `MaxWidth`; verify exact resource keys before referencing them.
- Do not assume theme resource keys such as `ContentDialogMaxHeight` or `ContentDialogMaxWidth` exist in every app/SDK version. Inspect the installed WinUI theme resources or define app-owned resources explicitly.
- Keep dialog actions consistent and keyboard accessible. Right alignment is a common desktop convention, not a universal platform rule.
- Long forms can remain a single scrolling page when sections are logically connected. Use a step wizard when the workflow has genuinely distinct phases, validation gates, or a meaningful sequence—not merely because the form is long.
- Test dialogs at the smallest supported window size and at increased text scale.

---

## 15. Globalization and right-to-left layout

- Use `FlowDirection` based on the active language/layout direction where the application supports RTL languages.
- Test the full page under RTL, not just text direction. Review margins, icon placement, navigation, table columns, alignment, keyboard flow, and directional imagery.
- Prefer logical leading/trailing alignment where APIs provide it; `Margin` and custom positioning may need explicit mirrored values.
- Mirror directional icons only when their meaning is directional. Do not mirror logos, product images, or non-directional symbols.
- Do not hardcode English-only widths or truncate translated strings based on assumptions about language length.

---

## 16. Theme materials and window appearance

- Follow the system theme at runtime when that is the product behavior. Theme dictionaries and `ThemeResource` are the primary tools for updating theme-dependent resources.
- Use `ResourceDictionary.ThemeDictionaries` for app-owned Light/Default/HighContrast values when custom resources need explicit variants.
- Mica is a Windows 11 system backdrop. Check runtime support (`MicaController.IsSupported` where using the controller API) and provide a readable solid-color fallback. Do not promise Mica on Windows 10.
- Acrylic and other backdrop materials have different intended use cases and support requirements; do not substitute a translucent material as the default background without checking platform guidance and performance/contrast.
- Preserve readable contrast and window content when transparency is disabled or the backdrop is unavailable.

---

## 17. Verification checklist

Do not mark a check passed unless the app was actually run under that condition.

### Window and layout
- [ ] Restore, maximize, snap, and manually resize the window.
- [ ] Test the smallest supported window size, then medium and wide windows.
- [ ] Check that content reflows rather than zooms or clips.
- [ ] Check dialogs, flyouts, tables, forms, and navigation during resizing.
- [ ] Test portrait orientation if it is a supported scenario.
- [ ] Test multi-window state restore and disconnected-monitor recovery if applicable.

### Monitor/DPI
- [ ] Record each attached monitor's configured scale factor.
- [ ] Launch at each available test scale where practical.
- [ ] Move the running window between monitors with different scales.
- [ ] Resize while on each monitor and check raster assets/custom rendering.
- [ ] Check custom HWND, DirectX, Win2D, WebView, or bitmap-backed surfaces separately.
- [ ] Check that app-owned cached pixel measurements refresh when their `XamlRoot` or monitor context changes.

### Text and accessibility
- [ ] Test Windows text scaling through the highest useful supported user setting (up to 225%).
- [ ] Check long titles, identifiers, buttons, table cells, and translated/pseudolocalized strings.
- [ ] Verify keyboard-only navigation, focus visibility, and focus restoration.
- [ ] Verify accessible names for icon-only controls.
- [ ] Test touch interaction if the app supports touch devices.

### Theme and motion
- [ ] Test Light and Dark where the app supports them.
- [ ] Test Windows High Contrast with custom brushes/templates.
- [ ] Test system theme changes while the app is running.
- [ ] Test custom animation behavior with Windows animations disabled.
- [ ] Check non-color cues for status and error states.

### Performance and data
- [ ] Test realistic collection sizes and confirm virtualization where intended.
- [ ] Test incremental loading separately from UI virtualization.
- [ ] Check whether live data updates preserve the user's scroll intent.
- [ ] Profile rather than assuming that a virtualized list is automatically fast.

---

## Microsoft references

Use the version selector on API reference pages and confirm compatibility with the repository's installed Windows App SDK.

- [Screen sizes, breakpoints, effective pixels, and multiples of four](https://learn.microsoft.com/windows/apps/design/layout/screen-sizes-and-breakpoints-for-responsive-design)
- [NavigationView and adaptive pane modes](https://learn.microsoft.com/windows/apps/design/controls/navigationview)
- [XamlRoot, RasterizationScale, and Changed](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.xamlroot)
- [Accessible text requirements and system text scale](https://learn.microsoft.com/windows/apps/design/accessibility/accessible-text-requirements)
- [TextBlock.IsTextTrimmed](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.textblock.istexttrimmed)
- [TextBlock.TextTrimming](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.textblock.texttrimming)
- [High Contrast themes](https://learn.microsoft.com/windows/apps/design/accessibility/high-contrast-themes)
- [Keyboard interactions](https://learn.microsoft.com/windows/apps/develop/input/keyboard-interactions)
- [CommandBar](https://learn.microsoft.com/windows/apps/design/controls/command-bar)
- [Scroll anchoring / IScrollAnchorProvider](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.iscrollanchorprovider)
- [AppWindow.SetPresenter](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindow.setpresenter)
- [WM_GETMINMAXINFO](https://learn.microsoft.com/windows/win32/winmsg/wm-getminmaxinfo)
- [GetScaleFactorForMonitor](https://learn.microsoft.com/windows/win32/api/shellscalingapi/nf-shellscalingapi-getscalefactorformonitor)
- [Mica and Acrylic system backdrops](https://learn.microsoft.com/windows/apps/develop/ui/system-backdrops)
- [Windows developer FAQ: WinUI 3 and Mica support](https://learn.microsoft.com/windows/apps/get-started/windows-developer-faq)
- [WM_DPICHANGED](https://learn.microsoft.com/windows/desktop/hidpi/wm-dpichanged)
