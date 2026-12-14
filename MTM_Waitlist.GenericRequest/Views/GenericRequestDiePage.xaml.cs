using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.GenericRequest.ViewModels;

namespace MTM_Waitlist.GenericRequest.Views;

public sealed partial class GenericRequestDiePage : Page
{
    public GenericRequestDiePage(GenericRequestDieViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public GenericRequestDieViewModel ViewModel { get; }

    /// <summary>
    /// Record the term as it is typed, without asking the plant. The reads happen on Enter and when the box loses
    /// focus, which are the two moments the requester is done typing. A change the step itself made — restoring a
    /// die, or writing the number of the part that was clicked — is already what the step holds, so it is not
    /// recorded again.
    /// </summary>
    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput
            || string.Equals(sender.Text, ViewModel.SearchText, StringComparison.Ordinal))
        {
            return;
        }

        ViewModel.NoteTypedTerm(sender.Text);
    }

    /// <summary>Read the term when the box loses focus, without requiring Enter or a button click.</summary>
    private void OnSearchLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is AutoSuggestBox box
            && !string.Equals(box.Text, ViewModel.SearchText, StringComparison.Ordinal))
        {
            ViewModel.NoteTypedTerm(box.Text);
        }

        _ = ViewModel.SearchOnFocusLostAsync();
    }

    /// <summary>Take a term submitted with Enter, or by clicking the search icon.</summary>
    private void OnSearchQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        ViewModel.NoteTypedTerm(sender.Text);

        if (ViewModel.SearchCommand.CanExecute(null))
        {
            _ = ViewModel.SearchCommand.ExecuteAsync(null);
        }
    }

    /// <summary>State the exact part behind the row that was clicked, so its dies can be shown.</summary>
    private void OnDiePartClicked(object sender, RoutedEventArgs e)
        => ViewModel.SelectPartFromItem((sender as FrameworkElement)?.DataContext);

    /// <summary>
    /// Mark or unmark the die whose card was clicked, the way the category step's cards choose a category.
    /// </summary>
    /// <remarks>
    /// The click is handled here rather than through the grid's selection because the card carries the choice: the
    /// outline and the tick follow the card's own flag, and clicking a card that is already marked unmarks it, so a
    /// request for several dies is built by tapping the ones it needs (FR-010).
    /// </remarks>
    private void DieGridView_ItemClick(object sender, ItemClickEventArgs e) => ViewModel.ToggleFromItem(e.ClickedItem);
}
