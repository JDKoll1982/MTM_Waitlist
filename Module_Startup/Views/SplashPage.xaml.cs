using System.ComponentModel;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Startup.Services;
using MTM_Waitlist.Module_Startup.ViewModels;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Startup.Views;

/// <summary>
/// The launch surface, and the stage the one window shows while a launch runs: it states how far the launch has
/// got, which operation it is on, and the cause of a stop in a strip along the bottom
/// (`contracts/launch-step-contract.md` §§3-4, `contracts/launch-concurrency-contract.md` §3; FR-002, FR-004,
/// FR-005, FR-031, FR-039).
/// </summary>
/// <remarks>
/// <para>
/// <b>The progress bar carries how far the launch has got, and the step under way is named beside it.</b> The name
/// is the step's own, so a stall is attributable to a named operation rather than to an anonymous hang (FR-031).
/// </para>
/// <para>
/// <b>The strip is a row of the layout rather than something laid over the block above it.</b> The progress block takes
/// its own row and the strip its own automatic row beneath it, so the two never share any pixels and a message cannot
/// cover what the person is reading. That is the whole of FR-005.
/// </para>
/// <para>
/// <b>The page owns the thread affinity; the view model stays a plain object.</b> A launch step's continuation runs off
/// the surface's thread, so the view model hands every change to whatever the surface gives it and this page gives it
/// the dispatcher. That is what keeps the view model drivable by a headless test while the window still updates safely.
/// </para>
/// </remarks>
internal sealed partial class SplashPage : Page, ILaunchStageSurface
{
    private readonly IApplicationHost _host;

    public SplashPage(SplashViewModel viewModel, IApplicationHost host)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(host);

        _host = host;

        // The state is resolved before the markup loads, so every binding sees its source on the first pass.
        ViewModel = viewModel;

        // Set before anything is drawn, so a line written by a launch that is already running is marshalled too.
        ViewModel.UiThreadMarshaller = SendToThisThread;

        InitializeComponent();

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        Unloaded += OnUnloaded;

        DrawState();
    }

    /// <summary>The launch's own state: how far it has got and the cause of a stop.</summary>
    internal SplashViewModel ViewModel { get; }

    /// <summary>
    /// Draws the state the page was constructed with, and again whenever the launch reports a change: every value it
    /// draws is the view model's current answer, so one redraw serves them all.
    /// </summary>
    private void DrawState()
    {
        ProgressTextBlock.Text = ViewModel.ProgressText;
        ErrorTextBlock.Text = ViewModel.Diagnosis ?? string.Empty;

        // The strip carries the cause of a stop, and it is away only when there is nothing to state.
        ErrorStrip.Visibility = string.IsNullOrWhiteSpace(ViewModel.Diagnosis)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs args) => DrawState();

    /// <summary>Runs a change on the thread that owns this page, which is the only thread that may draw it.</summary>
    private void SendToThisThread(Action work) => UiThread.Run(DispatcherQueue, work);

    /// <summary>Stops listening once the page is gone, so nothing tries to draw into a page that has left.</summary>
    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        Unloaded -= OnUnloaded;
    }

    /// <summary>
    /// Ends the process from the surface's own button bar.
    /// </summary>
    /// <remarks>
    /// The one window carries its own close box, so this is a second way out rather than the only one, and it runs the
    /// same ending the window's own close runs so the two routes cannot state different reasons or leave different
    /// things running (FR-008).
    /// </remarks>
    private async void OnCloseClick(object sender, RoutedEventArgs e) =>
        await EndProcessAsync("Startup_Launch.EndedByCloseButton".GetLocalized()).ConfigureAwait(true);

    /// <summary>
    /// Ends the process with its reason stated first when the one window is closed while the launch is running
    /// (FR-008).
    /// </summary>
    public Task RequestCloseAsync() => EndProcessAsync("Startup_Launch.EndedByWindowClose".GetLocalized());

    /// <summary>Stops the host and ends the process, stating why. A second caller is a no-op.</summary>
    /// <param name="reason">Why the process is ending, in the reader's words.</param>
    /// <returns>A task that completes when the process has ended.</returns>
    private Task EndProcessAsync(string reason) => ProcessEnding.EndOnceAsync(_host, reason);
}
