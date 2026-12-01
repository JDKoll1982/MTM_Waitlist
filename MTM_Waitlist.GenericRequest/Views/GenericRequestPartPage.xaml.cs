using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.GenericRequest.ViewModels;

namespace MTM_Waitlist.GenericRequest.Views;

public sealed partial class GenericRequestPartPage : Page
{
    public GenericRequestPartPage(GenericRequestPartViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += async (_, _) => await ViewModel.LoadAsync();
    }

    public GenericRequestPartViewModel ViewModel { get; }

    /// <summary>
    /// The box's own report, handed to the step unchanged: whether the change was typed, and what the box now holds.
    /// </summary>
    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        => _ = ViewModel.RestartSearchAsync(args.Reason == AutoSuggestionBoxTextChangeReason.UserInput, sender.Text);

    /// <summary>
    /// Put the part number in the box as the requester moves through the suggestions; the acceptance is the card or
    /// the submit, so arrowing through the list never starts a sequence read under them.
    /// </summary>
    private void OnSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
        => sender.Text = ViewModel.SuggestionTextFor(args.SelectedItem) ?? sender.Text;

    /// <summary>Take what the requester submitted, whether they picked a suggestion or typed the number.</summary>
    private void OnQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
        => _ = ViewModel.SubmitSearchAsync(args.ChosenSuggestion, sender.Text);

    /// <summary>
    /// Choosing a match is the acceptance: the card the requester clicked names the part the request is about.
    /// </summary>
    private void OnPartClicked(object sender, ItemClickEventArgs e)
        => _ = ViewModel.SelectPartFromItemAsync(e.ClickedItem);

    private void OnSequenceClicked(object sender, ItemClickEventArgs e)
        => _ = ViewModel.ChooseSequenceFromItemAsync(e.ClickedItem);
}
