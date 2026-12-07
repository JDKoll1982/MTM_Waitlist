using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using MTM_Waitlist.GenericRequest.ViewModels;

using Windows.System;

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
    /// Search as the term is typed, which is what narrows the cards beneath the box. A change the step itself made —
    /// restoring a part, or writing the number of the card that was clicked — is already what the step holds, so it
    /// is not a new question and is not asked again.
    /// </summary>
    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox box
            || string.Equals(box.Text, ViewModel.SearchText, StringComparison.Ordinal))
        {
            return;
        }

        _ = ViewModel.RestartSearchAsync(isUserInput: true, box.Text);
    }

    /// <summary>Take a typed number submitted with Enter, exactly as clicking the part's card takes it.</summary>
    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || sender is not TextBox box)
        {
            return;
        }

        e.Handled = true;
        _ = ViewModel.SubmitSearchAsync(box.Text);
    }

    /// <summary>
    /// Choosing a match is the acceptance: the card the requester clicked names the part the request is about.
    /// </summary>
    private void OnPartClicked(object sender, ItemClickEventArgs e)
        => _ = ViewModel.SelectPartFromItemAsync(e.ClickedItem);

    private void OnSequenceClicked(object sender, ItemClickEventArgs e)
        => _ = ViewModel.ChooseSequenceFromItemAsync(e.ClickedItem);
}
