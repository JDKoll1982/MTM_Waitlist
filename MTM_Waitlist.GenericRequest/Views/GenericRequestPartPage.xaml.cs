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
    /// Put the part number in the box as the requester moves through the suggestions, and nothing more.
    /// </summary>
    /// <remarks>
    /// Choosing a suggestion is navigation, not acceptance: it fires as the requester arrows through the list. An
    /// accepted part is taken on submit, where the control reports the item that was actually picked. Accepting here
    /// would rewrite the number they were part-way through typing and start a sequence read under them mid-word.
    /// </remarks>
    private void OnSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
        => sender.Text = ViewModel.SuggestionTextFor(args.SelectedItem) ?? sender.Text;

    private void OnQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
        => _ = ViewModel.SubmitSearchAsync(args.ChosenSuggestion, sender.Text);

    private void OnSequenceClicked(object sender, ItemClickEventArgs e)
        => _ = ViewModel.ChooseSequenceFromItemAsync(e.ClickedItem);
}
