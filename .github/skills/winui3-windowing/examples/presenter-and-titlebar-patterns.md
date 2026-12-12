# Windowing patterns (reference snippets)

These are patterns, not drop-in classes. Check the target Windows App SDK and adapt names/lifecycle to the existing application.

## Preferred minimum size (Windows App SDK 1.7+)

```csharp
if (AppWindow.Presenter is OverlappedPresenter presenter)
{
    // These values are window-coordinate dimensions, not XAML epx.
    // Convert the product's minimum usable size using the current window's
    // RasterizationScale and account for client/non-client dimensions.
    presenter.PreferredMinimumWidth = minimumWindowWidthInScreenPixels;
    presenter.PreferredMinimumHeight = minimumWindowHeightInScreenPixels;
}
```

## Fullscreen transition

```csharp
AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);

// Exit to the ordinary overlapped presentation.
AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
```

If the app must return to its previous maximized/restored state, remember that state before entering fullscreen and restore it deliberately.

## WinUI TitleBar control (Windows App SDK 1.7+)

XAML:

```xml
<Grid>
    <Grid.RowDefinitions>
        <RowDefinition Height="Auto" />
        <RowDefinition Height="*" />
    </Grid.RowDefinitions>

    <TitleBar x:Name="AppTitleBar" Title="My application" />
    <Frame x:Name="RootFrame" Grid.Row="1" />
</Grid>
```

Window constructor:

```csharp
public MainWindow()
{
    InitializeComponent();
    ExtendsContentIntoTitleBar = true;
    SetTitleBar(AppTitleBar);
}
```

The `TitleBar` control reserves/coordinates the title-bar region and system caption buttons. Verify its behavior and available properties against the project's exact SDK version.
