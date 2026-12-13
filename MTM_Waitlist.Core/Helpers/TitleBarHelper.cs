using System.Runtime.InteropServices;

using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

using Windows.UI;
using Windows.UI.ViewManagement;
using WinUIEx;

namespace MTM_Waitlist.Module_Core.Helpers;

// Helper class to workaround custom title bar bugs.
// DISCLAIMER: The resource key names and color values used below are subject to change. Do not depend on them.
// https://github.com/microsoft/TemplateStudio/issues/4516
internal class TitleBarHelper
{
    private const int WAINACTIVE = 0x00;
    private const int WAACTIVE = 0x01;
    private const int WMACTIVATE = 0x0006;

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, IntPtr lParam);

    public static void UpdateTitleBar(WindowEx window, ElementTheme theme)
    {
        // Title-bar colour customisation is a Windows 11 capability. Windows 10 is still a supported target
        // (app.manifest), and there the TitleBar properties are unavailable, so touching them throws. The
        // custom title bar itself keeps working; only its colours are left to the system.
        if (!window.ExtendsContentIntoTitleBar || !AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        var resolvedTheme = ResolveTheme(theme);
        ApplyButtonColors(window.AppWindow.TitleBar, resolvedTheme);
        RefreshActivationState(window);
    }

    private static ElementTheme ResolveTheme(ElementTheme theme)
    {
        if (theme == ElementTheme.Default)
        {
            var uiSettings = new UISettings();
            var background = uiSettings.GetColorValue(UIColorType.Background);

            theme = background == Colors.White ? ElementTheme.Light : ElementTheme.Dark;
        }

        if (theme == ElementTheme.Default)
        {
            theme = Application.Current.RequestedTheme == ApplicationTheme.Light ? ElementTheme.Light : ElementTheme.Dark;
        }

        return theme;
    }

    private static void ApplyButtonColors(AppWindowTitleBar titleBar, ElementTheme theme)
    {
        var foreground = theme switch
        {
            ElementTheme.Dark => Colors.White,
            ElementTheme.Light => Colors.Black,
            _ => Colors.Transparent
        };

        titleBar.ButtonForegroundColor = foreground;
        titleBar.ButtonHoverForegroundColor = foreground;
        titleBar.ButtonHoverBackgroundColor = Translucent(theme, 0x33);
        titleBar.ButtonPressedBackgroundColor = Translucent(theme, 0x66);
        titleBar.BackgroundColor = Colors.Transparent;
    }

    private static Color Translucent(ElementTheme theme, byte alpha) => theme switch
    {
        ElementTheme.Dark => Color.FromArgb(alpha, 0xFF, 0xFF, 0xFF),
        ElementTheme.Light => Color.FromArgb(alpha, 0x00, 0x00, 0x00),
        _ => Colors.Transparent
    };

    private static void RefreshActivationState(WindowEx window)
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var active = hwnd == GetActiveWindow();

        SendMessage(hwnd, WMACTIVATE, active ? WAINACTIVE : WAACTIVE, IntPtr.Zero);
        SendMessage(hwnd, WMACTIVATE, active ? WAACTIVE : WAINACTIVE, IntPtr.Zero);
    }

    public static void ApplySystemThemeToCaptionButtons(WindowEx window, UIElement? appTitleBar)
    {
        var frame = appTitleBar as FrameworkElement;
        if (frame != null)
        {
            UpdateTitleBar(window, frame.ActualTheme);
        }
    }
}
