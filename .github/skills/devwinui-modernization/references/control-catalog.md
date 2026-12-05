# DevWinUI control index

**This list is a research index, not an API reference.** It collects the control families the
toolkit documents, organized by the problem each family solves. It was assembled from the docs and
gallery and is **not** verified per version, and it is **not** exhaustive — the docs index is
larger, controls get added, and controls get renamed or merged between major versions.

Before you put any name from this file into a recommendation or into code:

1. Open the docs page for the control at the **version you are targeting**.
2. Confirm the type name, namespace, resource dictionary, key properties and events.
3. Check the breaking-change notes for a rename or a merge into another control.

Names that appear in other prompts, blog posts and gallery page titles are frequently **not** the
API name — a gallery page can be titled differently from the type it demonstrates. If a name
cannot be confirmed in the target version's docs or in the installed assembly, mark it
"unverified" and leave it out.

Use the list to ask *what problem can the toolkit solve here*, never as a shopping list of things
to adopt.

## Navigation, shell and windowing

`SidebarView`, `LineSidebar`, `BranchedMenu`, `BreadcrumbBar`, `BreadcrumbNavigator`, `Toolbar`,
`NavigationView` (MS Store style), `TabViewItem` (rounded style), `StepBar`, `Accordion`,
`TransitioningContentControl`, `ShyHeader`, `GoToTop`, `SnapLayoutManager`, `OptionsPageControl`,
`ModernSystemMenu`, `ModernWindowCaptionButtonToolTip`, `SystemTrayIcon`, `TaskbarHelper`,
`ThemeService` (Mica / Acrylic / transparent backdrops and tinting), `WindowManager` (min/max size),
`NavigationServiceEx` / `JsonNavigationService`.

## Settings, onboarding and landing

`SettingsCard`, `SettingsGroup`, `SimpleSettingsGroup`, `OptionsPageControl`, `ListViewItem`
(setting style), `OutOfBoxPage`, `WelcomeHero`, `HomePageHeader`, `OverviewPageHeader`,
`HeaderTile`, `TileControl`, `CheckUpdateControl`, `MainLandingPage` / `AllLandingPage` /
`SectionPage`.

## Dialogs, notifications and status

`Growl`, `MessageBox`, `WindowedContentDialog`, `ModalWindow`, `UacStyleDialogWindow`,
`StatusCenter`, `StatusMark`, `IssueLabel`, `StringInfoBadge` style, blue-informational `InfoBar`
(separate dictionary merge — confirm the path for your version).

## Buttons, inputs and pickers

`RichButton`, `FillButton`, `ProgressButton`, `HoldToConfirm`, `FlyoutMenuButton`, `CopyButton`,
`PinBox`, `SearchBox`, `InlineAutoCompleteTextBox`, `TextBox` extensions and validation,
`AutoSuggestBox` helpers, `DropdownColorPicker`, `ColorPalette`, `ColorSlideControl`, `EyeDropper`,
`DateTimePicker`, `ClockPicker`, `CalendarWithClock`, `RealClock`, `Countdown`,
`SegmentedSlider`, `SelectorBarSegmented`, `PagerControl`, `CheckBoxWithDescriptionControl`,
`Shortcut` / `ShortcutPreview` / `ShortcutWithTextLabel` / `KeyVisual`, `PickCredential`,
`RequestWindowsPIN`, and the button, combo box, radio button, selector bar, hyperlink and list-item
styles.

## Layout, containers and cards

`Card`, `InfoCard`, `GoToCard`, `ElementGroup`, `Divider`, `SwitchPresenter`, `UniformGrid`,
`FlexPanel`, `CirclePanel`, `HoneycombPanel`, `LoopPanel`, `WordWrapPanel`, `LayoutTransformer`,
`AutoScrollView`, `HorizontalScrollContainer`, `ShowMore`, `Spoiler`, `OpacityMaskView`,
`LinearGradientBlurPanel`, `BorderPanel` and the info/warning/error/success border styles,
`CardGridStyle`, `CardPanelStyle`.

## Progress, steppers and data visualization

`LoadingIndicator`, `LoadingState`, `Shimmer`, `OrbitLoadingIndicator`, `ArcProgress`,
`WaveProgressBar`, `StorageBar`, `StorageRing`, `SegmentedMeter`, `ProgressStepper`,
`VisualStepper`, `MorphingWizard`, `Timeline` / `Timeline2`, `Roadmap`, `LiveGraph`,
`SpeedGraph` / `SpeedGraph2`, `DonutChart`, `GitHubActivityGrid`, `Diagram`, `Radar`, `WorldMap`,
`SpectrumAnalyzer`, `SpectrumVisualizer`, `WaveformTimeline`, `AudioWave`, `DigitalSegment`,
`SegmentChar`, `Stars`.

> `ProgressRing` and `IndeterminateProgressBar` were folded into `LoadingIndicator` in the 11.0.0
> line. Confirm which form your target version uses before naming either.

## Media, images, text and visual polish

`CarouselView` / `CarouselView2`, `StoreCarousel`, `HeaderCarousel`, `ContentSlider`, `CoverFlow`,
`ImageFrame`, `BlendedImage`, `CompareSlider`, `GifImage`, `AnimatedImage`, `Magnifier`,
`ProfileControl`, `DiffView`, `QRCode`, `Barcode`, `TableOfContents` / `AnimatedToc`,
`AnimatedTextBlock`, `ShimmerTextBlock`, `TextHighlight`, `OutlineTextControl`,
`LongShadowTextBlock`, `ScrambledText`, `RichTextFormatter`.

Effects — opt-in only, and only for an app whose owner asked for an expressive treatment:
`BorderBeam`, `GlowingBorder`, `EdgeLighting`, `FrostedGlass`, `BlurEffectControl`, `BlurEffectBrush`,
`ImageEffectBrush`, `CompositionShadow`, `ColorShadow`, `ForegroundFocusEffects`, `PerspectiveZoom`,
`ParallaxTilt`, `Hover3DCard`, `ConfettiCannon`, `AnimatedGradient`, `Hatch`, `Halo`, `SplitCircle`,
`Bubble`, `Gooey`, `SnowFlakeEffect`, `WanderingParticles`, `Watermark`, `TextGlitchEffect`,
`TextMorphEffect`, `TextBlockStrokeView`, and the `DevWinUI.Shader` background family (requires
TFM ≥ 22621).

## Icons, markup extensions, attached properties and helpers

`FontIcon` markup extension (large named Fluent icon set), `ThemedIcon`, `LayeredFontIcons`,
`CircleIcon`, `MaterialAttach` (combo box, auto-suggest, command bar, flyout, tooltip, date and
time picker), `MenuFlyoutAttach`, `FlipViewAttach`, `SquircleClipAttach`, `BrushAttach`,
`PanelAttach`, `TextBlockHelper`, `EnumValuesExtension`, `ResourceStringExtension`,
`AncestorBindingExtension`, animation extensions, `DelegateCommand`, converters,
`GlobalKeyboardHook`, `GlobalMouseHook`.

## Numbered variants

Several controls ship in numbered variants (`CarouselView2`, `Timeline2`, `KeyVisual2`,
`SpeedGraph2`, `SpeedGraph`). They are separate controls, not aliases — read both pages before
recommending or substituting one for the other.

## Existing implementation → possible DevWinUI answer

A prompt, not a mapping. Validate each row against the target version's docs and the actual code.

| Existing implementation | Possible answer |
| --- | --- |
| Basic `Button` | `RichButton` / `FillButton` / `ProgressButton` |
| Manually built information card | `Card` / `InfoCard` |
| Custom expandable section | `Accordion` / `Spoiler` / `ShowMore` |
| Hand-built breadcrumb | `BreadcrumbBar` / `BreadcrumbNavigator` |
| Basic progress indication | `LoadingIndicator` / `ArcProgress` / `WaveProgressBar` |
| Custom notification overlay | `Growl` / `StatusCenter` |
| Repeated `Grid`/`StackPanel` settings rows | `SettingsCard` / `SettingsGroup` |
| Hand-built segmented selector | `SelectorBarSegmented` |
| Hand-built step indicator | `StepBar` / `ProgressStepper` |
| Repeated navigation chrome | `SidebarView` / `LineSidebar` |
| Plain image display | `ImageFrame` / `AnimatedImage` |
| Hand-built content carousel | `CarouselView` |
| Custom color selection | `ColorPalette` / `DropdownColorPicker` |
| Verbose `FontIcon` glyph codes | the icon markup extension |
| Hand-rolled hotkey capture | `Shortcut` family |
| Hand-rolled validation on text input | `TextBox` validation helpers |

## Per-control investigation checklist

Record these for every control, style or helper you intend to recommend. An item you cannot fill
in is an item you cannot recommend.

- What it does, and which problem in **this** app it solves.
- Typical scenarios and the docs example.
- Required package, XAML namespace, resource dictionary merge, and transitive dependencies.
- Key properties and events.
- Data-binding and MVVM compatibility.
- Customization and templating options.
- Theme support — light, dark and high contrast.
- Accessibility — automation peer, name and role, keyboard behavior.
- Performance implications — composition layers, animation, virtualization.
- Minimum supported Windows version and TFM.
- Known limitations, plus the breaking-change note if it was renamed or merged.
- Docs link for the targeted version.
