using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Startup.Services;
using MTM_Waitlist.Module_Startup.ViewModels;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Startup.Views;

/// <summary>
/// The blocked stage: the single surface a stopped launch shows. It states the cause, offers only the actions
/// that could remove it, lists what a reset will touch before anything is reset, and ends the process with its
/// reason stated when the person closes it
/// (`contracts/launch-step-contract.md` §4, §5; FR-004, FR-008, FR-016, FR-017, FR-018, FR-019).
/// </summary>
/// <remarks>
/// <para>
/// <b>It is shown only when the person is needed.</b> The view model offers the fault to the repair policy first, and a
/// fault that can be put right without asking is put right and the launch carries on. The stage then stays collapsed —
/// and the host has not swapped to it — so no prompt is raised rather than one appearing and taking itself away
/// (FR-019).
/// </para>
/// <para>
/// <b>The reset is asked about before it runs.</b> What a reset would touch and whether it runs at all are the view
/// model's answers; the page names the question, which needs a window.
/// </para>
/// <para>
/// <b>Closing the one window ends the process with its reason stated first.</b> The stage answers the window's close
/// through <see cref="RequestCloseAsync"/>, and the surface's own close control reaches the same ending, so a stop that
/// the person closes is never reported as a crash (FR-008).
/// </para>
/// </remarks>
internal sealed partial class BlockedStatePage : Page, ILaunchStageSurface
{
    private readonly ILaunchPipeline _pipeline;

    public BlockedStatePage(BlockedStateViewModel viewModel, ILaunchPipeline pipeline, WindowEx? window)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(pipeline);

        // Resolved before the markup loads, so every binding sees its source on the first pass.
        ViewModel = viewModel;
        _pipeline = pipeline;

        InitializeComponent();
    }

    /// <summary>The stopped launch's state, which owns the cause, the remedies and the reset.</summary>
    internal BlockedStateViewModel ViewModel { get; }

    /// <summary>
    /// Offers the fault to the repair policy and reveals the stage only when the person is needed.
    /// </summary>
    /// <returns>A task that completes when the stage has been decided.</returns>
    internal async Task StartAsync() => ShowWhen(await ViewModel.PrepareAndReportAsync().ConfigureAwait(true));

    /// <summary>Starts the application again, which is how the failed work is repeated (FR-016).</summary>
    private void OnRetryClick(object sender, RoutedEventArgs e) => ViewModel.RetryCommand.Execute(null);

    /// <summary>
    /// Shows exactly what a reset will touch and resets only if the person agrees to that list (FR-018).
    /// </summary>
    private async void OnRestoreDefaultsClick(object sender, RoutedEventArgs e) =>
        await ViewModel.RestoreDefaultsIfAgreedAsync(AppDialogs.AskForActAsync);

    /// <summary>Ends the process from the surface's own close control, with its reason stated first (FR-008).</summary>
    private void OnCloseClick(object sender, RoutedEventArgs e) => EndWithReason();

    /// <summary>
    /// Ends the process with the stop's own reason when the one window is closed while the stop is showing (FR-008).
    /// </summary>
    public Task RequestCloseAsync()
    {
        EndWithReason();

        return Task.CompletedTask;
    }

    /// <summary>Reveals the stage when the person is needed, and leaves it as it is otherwise.</summary>
    private void ShowWhen(bool isNeeded) => RootGrid.Visibility = isNeeded ? Visibility.Visible : RootGrid.Visibility;

    /// <summary>
    /// States why the process is ending and ends it through the launch, which is the only thing that may end it
    /// (FR-008).
    /// </summary>
    private void EndWithReason() => ProcessEnding.EndOnce(_pipeline, ViewModel.CloseReasonText);
}
