using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Settings.ViewModels;
using MTM_Waitlist.Module_Shared.Dialogs;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Settings.Views;

/// <summary>
/// The Work-Center-keyed picture screen, shown in its own window owned by the main one
/// (014-adopt-lab-design-system, FR-001).
/// </summary>
/// <remarks>
/// The windowed host reports its button press after it has closed and cannot refuse one, so the orphan question is
/// asked before the window opens and a failed save reports itself afterwards. The edits stay in the view model, so
/// nothing typed is lost and the screen is one press away.
/// </remarks>
public sealed partial class WorkCenterImagesDialog : UserControl
{
    private readonly WorkCenterImagesDialogViewModel _viewModel;

    public WorkCenterImagesDialog(WorkCenterImagesDialogViewModel viewModel)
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
    public static Task<bool> ShowOverAsync(Window? owner, WorkCenterImagesDialogViewModel viewModel) =>
        owner is null ? Task.FromResult(false) : new WorkCenterImagesDialog(viewModel).ShowWindowedAsync(owner);

    private async Task<bool> ShowAndSaveAsync(Window owner)
    {
        await _viewModel.LoadAsync();
        await _viewModel.OfferOrphanPruneAsync(AppDialogs.AskForActAsync);

        var host = WindowedDialogHost.Create(
            owner,
            "Work Center Images",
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
