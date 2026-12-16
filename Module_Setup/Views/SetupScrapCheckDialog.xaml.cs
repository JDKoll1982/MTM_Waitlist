using System.ComponentModel;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.ViewModels;
using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Module_Setup.Views;

/// <summary>
/// The results window of the Scrap Type card's Check Work Order button: every scrap name the work order's subordinate
/// parts state, one line per part and field. Picking a line and accepting returns its scrap type to the card.
/// </summary>
public sealed partial class SetupScrapCheckDialog : UserControl
{
    private DevWinUI.WindowedContentDialog? _host;

    public SetupScrapCheckDialog(SetupScrapCheckDialogViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = ViewModel;

        MinWidth = DialogSizing.MinWidth;
        Width = DialogSizing.MaxWidth;
        MaxHeight = DialogSizing.MaxBodyHeight;
    }

    public SetupScrapCheckDialogViewModel ViewModel { get; }

    public Task<string?> ShowWindowedAsync(
        Window owner,
        string normalizedWorkOrder,
        string sequenceNumber,
        IReadOnlyList<SetupScrapNameMatch> matches) =>
        WindowedDialogHost.ReleaseAfterAsync(
            () => ShowAndAcceptAsync(owner, normalizedWorkOrder, sequenceNumber, matches),
            Release);

    private async Task<string?> ShowAndAcceptAsync(
        Window owner,
        string normalizedWorkOrder,
        string sequenceNumber,
        IReadOnlyList<SetupScrapNameMatch> matches)
    {
        ViewModel.Initialize(normalizedWorkOrder, sequenceNumber, matches);

        _host = WindowedDialogHost.Create(
            owner,
            ViewModel.TitleText,
            this,
            ViewModel.AcceptText,
            ViewModel.CancelText,
            MessageDialogButton.Act);

        _host.IsPrimaryButtonEnabled = ViewModel.HasSelection;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;

        var result = await _host.ShowAsync();

        ViewModel.Complete(result == ContentDialogResult.Primary);
        return ViewModel.AcceptedScrapType;
    }

    private void Release()
    {
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _host = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e) =>
        _host?.IsPrimaryButtonEnabled = ViewModel.HasSelection;
}
