using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Settings.ViewModels;
using MTM_Waitlist.Module_Shared.Dialogs;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Settings.Views;

/// <summary>
/// The Item-keyed picture screen. Its code-behind constructs
/// <see cref="RequestItemImagesDialogViewModel"/>, which is what makes the rename and the re-pointing one
/// change rather than two.
/// </summary>
/// <remarks>
/// The windowed host reports its button press after it has closed and cannot refuse one, so a save that fails reports
/// itself through the shared message window afterwards rather than holding this one open. The edits stay in the view
/// model, so the editor is one press away and nothing typed is lost (014-adopt-lab-design-system, FR-001, FR-027).
/// </remarks>
public sealed partial class RequestItemImagesDialog : UserControl
{
    private readonly RequestItemImagesDialogViewModel _viewModel;

    public RequestItemImagesDialog(RequestItemImagesDialogViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        Editor.Attach(_viewModel);

        MinWidth = DialogSizing.MinWidth;
        Width = DialogSizing.MaxWidth;
        MaxHeight = DialogSizing.MaxBodyHeight;
    }

    /// <summary>
    /// Opens the screen in its own window, owned by <paramref name="owner"/>, loads it and saves what was chosen.
    /// </summary>
    /// <param name="owner">The application window the screen is centred on and belongs to.</param>
    /// <returns><see langword="true"/> when the chosen pictures were saved.</returns>
    public Task<bool> ShowWindowedAsync(Window owner) =>
        WindowedDialogHost.ReleaseAfterAsync(() => ShowAndSaveAsync(owner), Editor.Detach);

    /// <summary>
    /// Opens the screen over the application's own window, when there is one to own it.
    /// </summary>
    /// <param name="owner">The application window, or null when there is none yet.</param>
    /// <param name="viewModel">The screen's state.</param>
    /// <returns><see langword="true"/> when the chosen pictures were saved.</returns>
    public static Task<bool> ShowOverAsync(Window? owner, RequestItemImagesDialogViewModel viewModel) =>
        owner is null ? Task.FromResult(false) : new RequestItemImagesDialog(viewModel).ShowWindowedAsync(owner);

    private async Task<bool> ShowAndSaveAsync(Window owner)
    {
        await _viewModel.LoadAsync();

        var host = WindowedDialogHost.Create(
            owner,
            _viewModel.Title,
            this,
            "Save",
            "Cancel",
            MessageDialogButton.Act);

        // Save stays disabled while the catalog is unavailable.
        host.IsPrimaryButtonEnabled = _viewModel.CanSave;

        var result = await host.ShowAsync();

        return await _viewModel
            .CompleteAsync(
                result == ContentDialogResult.Primary,
                AppDialogs.AskForActAsync,
                () => ShowWindowedAsync(owner))
            .ConfigureAwait(true);
    }
}
