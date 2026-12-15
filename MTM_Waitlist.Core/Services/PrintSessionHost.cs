using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Printing;

using MTM_Waitlist.Module_Core.Helpers;

using Windows.Foundation;
using Windows.Graphics.Printing;

namespace MTM_Waitlist.Module_Core.Services;

/// <summary>
/// Owns one <see cref="PrintManager"/> handler per window so the report and AIGA label print documents never
/// race two <c>PrintTaskRequested</c> handlers on the same window.
/// </summary>
public static class PrintSessionHost
{
    private static readonly object Gate = new();
    private static readonly Dictionary<IntPtr, WindowEntry> Windows = new();

    private sealed class WindowEntry
    {
        public required PrintManager Manager { get; init; }
        public PrintDocument? Document { get; set; }
        public IPrintDocumentSource? Source { get; set; }
        public string Title { get; set; } = "Report";
        public PrintOrientation Orientation { get; set; } = PrintOrientation.Default;
        public TypedEventHandler<PrintManager, PrintTaskRequestedEventArgs>? Handler { get; set; }
    }

    public static bool IsSupported() => PrintManager.IsSupported();

    public static bool EnsureRegistered(Window window)
    {
        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            lock (Gate)
            {
                if (Windows.ContainsKey(hwnd))
                {
                    return true;
                }

                var manager = PrintManagerInterop.GetForWindow(hwnd);
                var entry = new WindowEntry { Manager = manager };
                TypedEventHandler<PrintManager, PrintTaskRequestedEventArgs> handler = (_, args) => OnPrintTaskRequested(hwnd, args);
                entry.Handler = handler;
                manager.PrintTaskRequested += handler;
                Windows[hwnd] = entry;
                return true;
            }
        }
        catch (Exception exception)
        {
            AppLog.Warn(
                "Printing",
                $"The print manager could not be registered: {exception.GetType().Name}: {exception.Message}");
            return false;
        }
    }

    public static void Unregister(Window window)
    {
        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            lock (Gate)
            {
                if (!Windows.Remove(hwnd, out var entry))
                {
                    return;
                }

                if (entry.Handler is not null)
                {
                    entry.Manager.PrintTaskRequested -= entry.Handler;
                }
            }
        }
        catch (Exception exception)
        {
            AppLog.Warn(
                "Printing",
                $"The print manager could not be released: {exception.GetType().Name}: {exception.Message}");
        }
    }

    public static async Task<bool> ShowPrintDialogAsync(
        Window window,
        PrintDocument document,
        string taskTitle,
        PrintOrientation orientation)
    {
        if (!EnsureRegistered(window))
        {
            return false;
        }

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        lock (Gate)
        {
            if (!Windows.TryGetValue(hwnd, out var entry))
            {
                return false;
            }

            entry.Document = document;
            entry.Source = document.DocumentSource;
            entry.Title = taskTitle;
            entry.Orientation = orientation;
        }

        try
        {
            await PrintManagerInterop.ShowPrintUIForWindowAsync(hwnd);
            return true;
        }
        catch (Exception exception)
        {
            AppLog.Warn(
                "Printing",
                $"The print dialog could not be shown: {exception.GetType().Name}: {exception.Message}");
            return false;
        }
    }

    private static void OnPrintTaskRequested(IntPtr hwnd, PrintTaskRequestedEventArgs args)
    {
        WindowEntry? entry;
        lock (Gate)
        {
            Windows.TryGetValue(hwnd, out entry);
        }

        if (entry?.Source is not { } source)
        {
            return;
        }

        var task = args.Request.CreatePrintTask(entry.Title, request => request.SetSource(source));
        task.Options.Orientation = entry.Orientation;
    }
}
