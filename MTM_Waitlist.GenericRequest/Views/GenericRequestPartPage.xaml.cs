using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.Services;
using MTM_Waitlist.GenericRequest.ViewModels;

namespace MTM_Waitlist.GenericRequest.Views;

public sealed partial class GenericRequestPartPage : Page
{
    /// <summary>
    /// How many characters the requester has to type before both plant systems are asked. A read per keystroke would
    /// be a plant-system connection per letter.
    /// </summary>
    private const int MinimumSearchLength = 2;

    /// <summary>
    /// How long typing has to stop before the term is read. Short enough that a pause reads as the requester finishing
    /// a word, long enough that ten characters typed at speed are one read rather than ten (PERF-001).
    /// </summary>
    private static readonly TimeSpan s_pauseAfterTyping = TimeSpan.FromMilliseconds(300);

    private readonly PausedSearch _search = new(s_pauseAfterTyping);


    public GenericRequestPartPage(GenericRequestPartViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += async (_, _) => await ViewModel.LoadAsync();
    }

    public GenericRequestPartViewModel ViewModel { get; }

    private async void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        if (sender.Text.Length < MinimumSearchLength)
        {
            // Nothing to read yet, and anything already in flight is about a term the requester has just erased.
            _search.Cancel();
            return;
        }

        await _search.RestartAsync((attempt, token) => ViewModel.SearchAsync(attempt, token));
    }

    /// <summary>
    /// Put the part number in the box as the requester moves through the suggestions, and nothing more.
    /// </summary>
    /// <remarks>
    /// Choosing a suggestion is navigation, not acceptance: it fires as the requester arrows through the list. An
    /// accepted part is taken on submit, where the control reports the item that was actually picked. Accepting here
    /// would rewrite the number they were part-way through typing and start a sequence read under them mid-word.
    /// </remarks>
    private void OnSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is GenericRequestPartOption part)
        {
            sender.Text = part.PartNumber;
        }
    }

    private async void OnQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (args.ChosenSuggestion is GenericRequestPartOption chosen)
        {
            await ViewModel.SubmitQueryAsync(chosen, sender.Text);
            return;
        }

        await _search.RunNowAsync((attempt, token) => ViewModel.SearchAsync(attempt, token));

        await ViewModel.SubmitQueryAsync(null, sender.Text);
    }

    private async void OnSequenceClicked(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is GenericRequestSequenceOption sequence)
        {
            await ViewModel.ChooseSequenceAsync(sequence);
        }
    }
}
