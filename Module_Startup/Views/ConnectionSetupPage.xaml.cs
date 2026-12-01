using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using MTM_Waitlist.Module_Startup.Services;
using MTM_Waitlist.Module_Startup.ViewModels;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Startup.Views;

/// <summary>
/// The first-run connection stage: it asks for the details this computer needs, proves them by connecting, and keeps
/// them before the launch carries on to machine setup or sign-in.
/// </summary>
/// <remarks>
/// <para>
/// <b>It is shown only when nothing supplies a connection.</b> The launch reaches this stage because
/// <c>read-local-settings</c> found nothing to read, so there is no store to consult and nobody to check a sign-in
/// against. Once the details are kept, the same step is retried and the launch continues from there — machine setup
/// if this computer is still unconfigured, otherwise sign-in or the main screens.
/// </para>
/// <para>
/// <b>A password is typed here and nowhere else.</b> The two <see cref="PasswordBox"/> controls are read only at the
/// click, into the view model, which hands them to the store that encrypts them for this account. Nothing prints
/// them and nothing writes them to the repository.
/// </para>
/// <para>
/// <b>Closing states its reason.</b> Escape and the Close control end the launch the way any other abandoned stage
/// does, so a stop the person chose is never reported as a crash (FR-008).
/// </para>
/// </remarks>
internal sealed partial class ConnectionSetupPage : Page, ILaunchStageSurface
{
    /// <summary>The catalogue entry the launch is carried on from once the details are kept.</summary>
    private const string LocalSettingsStepId = "read-local-settings";

    private readonly ILaunchPipeline _pipeline;

    public ConnectionSetupPage(ConnectionSetupViewModel viewModel, ILaunchPipeline pipeline)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(pipeline);

        ViewModel = viewModel;
        _pipeline = pipeline;

        InitializeComponent();

        ViewModel.DetailsKept += OnDetailsKept;
        Unloaded += OnUnloaded;
    }

    /// <summary>What the person is being asked for, and whether what they typed answered.</summary>
    internal ConnectionSetupViewModel ViewModel { get; }

    /// <summary>Ends the launch with its reason stated when the one window is closed while this stage shows.</summary>
    public Task RequestCloseAsync()
    {
        EndWithReason();

        return Task.CompletedTask;
    }

    private void OnMySqlPasswordChanged(object sender, RoutedEventArgs e) =>
        ViewModel.MySqlPassword = ((PasswordBox)sender).Password;

    private void OnVisualPasswordChanged(object sender, RoutedEventArgs e) =>
        ViewModel.VisualPassword = ((PasswordBox)sender).Password;

    private void OnEscapeInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        EndWithReason();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => EndWithReason();

    /// <summary>
    /// Proves the details and carries the launch on from the step that was waiting for them.
    /// </summary>
    /// <remarks>
    /// The decision to carry the launch on is the view model's; this handler only hands it the click.
    /// </remarks>
    private async void OnContinueClick(object sender, RoutedEventArgs e) =>
        await ViewModel.ContinueCommand.ExecuteAsync(null).ConfigureAwait(true);

    /// <summary>
    /// Carries the launch on once the details are kept, resuming the step that was waiting for them.
    /// </summary>
    /// <remarks>
    /// The details are kept and applied to this process, so the step that failed can now read them. Retrying it
    /// resumes the launch exactly where it stopped: what happens next is the pipeline's answer, not this page's.
    /// </remarks>
    private void OnDetailsKept(object? sender, EventArgs args) =>
        _ = LaunchResume.FromAsync(_pipeline, LocalSettingsStepId);

    /// <summary>Stops listening once the stage is gone.</summary>
    private void OnUnloaded(object sender, RoutedEventArgs e) => ViewModel.DetailsKept -= OnDetailsKept;

    private void EndWithReason() =>
        ProcessEnding.EndOnce(_pipeline, "The connection details were not supplied, so this computer cannot reach the records store.");
}
