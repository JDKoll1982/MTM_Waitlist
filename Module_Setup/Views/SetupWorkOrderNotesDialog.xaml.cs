using System.ComponentModel;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.ViewModels;
using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Module_Setup.Views;

/// <summary>
/// The work-order notes scan window opened from the Current Dunnage card. It shows every possible dunnage
/// candidate the notes produced, once per part; the reader checks the parts that are real matches and adds them.
/// The View notes button opens the notes with the phrases that named that part highlighted.
/// </summary>
public sealed partial class SetupWorkOrderNotesDialog : UserControl
{
    private DevWinUI.WindowedContentDialog? _host;
    private Window? _owner;

    public SetupWorkOrderNotesDialog(SetupWorkOrderNotesDialogViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = ViewModel;

        MinWidth = DialogSizing.MinWidth;
        Width = DialogSizing.MaxWidth;
        MaxHeight = DialogSizing.MaxBodyHeight;
    }

    public SetupWorkOrderNotesDialogViewModel ViewModel { get; }

    public Task<IReadOnlyList<SetupDunnagePart>?> ShowWindowedAsync(
        Window owner,
        string normalizedWorkOrder,
        string sequenceNumber) =>
        WindowedDialogHost.ReleaseAfterAsync(
            () => ShowAndAcceptAsync(owner, normalizedWorkOrder, sequenceNumber),
            Release);

    private async Task<IReadOnlyList<SetupDunnagePart>?> ShowAndAcceptAsync(
        Window owner,
        string normalizedWorkOrder,
        string sequenceNumber)
    {
        _owner = owner;
        _host = WindowedDialogHost.Create(
            owner,
            ViewModel.TitleText,
            this,
            ViewModel.AcceptText,
            ViewModel.CancelText,
            MessageDialogButton.Act);

        _host.IsPrimaryButtonEnabled = ViewModel.HasSelection;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;

        await ViewModel.InitializeAsync(normalizedWorkOrder, sequenceNumber);
        var result = await _host.ShowAsync();

        ViewModel.Complete(result == ContentDialogResult.Primary);
        return ViewModel.AcceptedParts;
    }

    private void Release()
    {
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.MarkClosed();
        _owner = null;
        _host = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e) =>
        _host?.IsPrimaryButtonEnabled = ViewModel.HasSelection;

    private async void OnViewNotesClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: SetupDunnageNoteCandidate candidate })
        {
            return;
        }

        if (_owner is not { } owner)
        {
            return;
        }

        try
        {
            await App.GetService<SetupWorkOrderNoteViewerDialog>().ShowWindowedAsync(
                owner,
                ViewModel.WorkOrderText,
                ViewModel.SequenceText,
                candidate,
                ViewModel.Notes);
        }
        catch (Exception ex)
        {
            AppLog.Error("SetupNotesScan", ex, "Opening the notes viewer failed.");
        }
    }
}
