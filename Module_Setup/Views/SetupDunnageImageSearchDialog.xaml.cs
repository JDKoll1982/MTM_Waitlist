using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.ViewModels;
using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Module_Setup.Views;

/// <summary>
/// Image-backed Dunnage part search dialog used from the Dunnage &amp; Scrap page.
/// Selecting a card returns the chosen part to the caller, which adds it to the
/// pair's dunnage assignments.
/// </summary>
/// <remarks>
/// <para>
/// The body of a windowed dialog rather than a dialog of its own: it opens in its own window owned by the main one,
/// so it is centred on that window and stays in front of it (014-adopt-lab-design-system, FR-001, FR-002).
/// </para>
/// <para>
/// The catalogue is drawn by <c>DunnageCatalogueView</c>, the same control the generic request's dunnage page
/// hosts, so the two surfaces cannot offer different parts (018, FR-002). What is left here is the host's own job:
/// the window, its size, and the rule that nothing is accepted until a card is chosen.
/// </para>
/// <para>
/// A card's click is the choice and the way out: clicking a part selects it and accepts it, closing the dialog, the
/// way the generic request's dunnage page moves on from the card that was clicked. The host reports a button press
/// after it has already closed, and offers no way to cancel one, so the accept button is disabled until a card is
/// chosen rather than the window refusing to close. The window sizes itself from the shared dialog scale instead of
/// the height and width it used to declare (FR-004).
/// </para>
/// </remarks>
public sealed partial class SetupDunnageImageSearchDialog : UserControl
{
    private DevWinUI.WindowedContentDialog? _host;
    private bool _acceptingSelection;

    public SetupDunnageImageSearchDialog(SetupDunnageImageSearchDialogViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = ViewModel;

        MinWidth = DialogSizing.MinWidth;
        Width = DialogSizing.MaxWidth;
        MaxHeight = DialogSizing.MaxBodyHeight;
    }

    public SetupDunnageImageSearchDialogViewModel ViewModel { get; }

    /// <summary>The part chosen by the user, or <c>null</c> when the dialog was dismissed.</summary>
    public SetupDunnagePart? SelectedPart => ViewModel.SelectedPart;

    /// <summary>
    /// Opens the search in its own window, owned by <paramref name="owner"/>.
    /// </summary>
    /// <param name="owner">The application window the search is centred on and belongs to.</param>
    /// <returns>The part chosen, or <c>null</c> when the window was dismissed without one.</returns>
    public async Task<SetupDunnagePart?> ShowWindowedAsync(Window owner)
    {
        _host = WindowedDialogHost.Create(
            owner,
            "Search Dunnage Parts by Image",
            this,
            LocalizeOrDefault("Setup_DunnageSearch.Accept", "Use this part"),
            LocalizeOrDefault("Setup_DunnageSearch.Cancel", "Cancel"),
            MessageDialogButton.Act);

        // Nothing to accept until a card is chosen, and the host cannot refuse to close, so the button carries the rule.
        _host.IsPrimaryButtonEnabled = ViewModel.SelectedPart is not null;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ViewModel.Catalogue.PartCardClicked += OnPartCardClicked;

        try
        {
            await ViewModel.InitializeAsync();

            var result = await _host.ShowAsync();

            return result == ContentDialogResult.Primary ? SelectedPart : null;
        }
        finally
        {
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            ViewModel.Catalogue.PartCardClicked -= OnPartCardClicked;
            _host = null;
            _acceptingSelection = false;
        }
    }

    /// <summary>The accept button follows the chosen card, whenever the view model's own state changes.</summary>
    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) =>
        _host?.IsPrimaryButtonEnabled = ViewModel.SelectedPart is not null;

    /// <summary>
    /// A card's click has already chosen the part, so the dialog accepts that choice and closes. The click is
    /// handed to the host's own accept button on the next dispatcher turn, once the card's click event has
    /// finished, so the way out is the same primary result the accept button produces.
    /// </summary>
    private void OnPartCardClicked(object? sender, EventArgs e)
    {
        if (_acceptingSelection || _host is null)
        {
            return;
        }

        _acceptingSelection = true;
        if (!DispatcherQueue.TryEnqueue(AcceptChosenPartAndClose))
        {
            _acceptingSelection = false;
        }
    }

    private void AcceptChosenPartAndClose()
    {
        if (_host is null || ViewModel.SelectedPart is null)
        {
            _acceptingSelection = false;
            return;
        }

        _host.IsPrimaryButtonEnabled = true;

        var primaryButton = FindNamedButton(XamlRoot?.Content as DependencyObject, "PrimaryButton");
        if (primaryButton is null)
        {
            _acceptingSelection = false;
            return;
        }

        new ButtonAutomationPeer(primaryButton).Invoke();
    }

    private static Button? FindNamedButton(DependencyObject? root, string name)
    {
        if (root is null)
        {
            return null;
        }

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);

            if (child is Button button && string.Equals(button.Name, name, StringComparison.Ordinal))
            {
                return button;
            }

            if (FindNamedButton(child, name) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    private static string LocalizeOrDefault(string key, string fallback)
    {
        var localized = key.GetLocalized();
        return string.Equals(localized, key, StringComparison.Ordinal) ? fallback : localized;
    }
}
