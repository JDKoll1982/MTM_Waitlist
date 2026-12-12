using Microsoft.UI.Xaml;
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
    /// Record the term as it is typed, without asking the plant. The reads happen on Enter and when the box loses
    /// focus, which are the two moments the requester is done typing (owner direction, 2026-12-07). A change the step
    /// itself made — restoring a part, or writing the number of the card that was clicked — is already what the step
    /// holds, so it is not recorded again.
    /// </summary>
    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox box
            || string.Equals(box.Text, ViewModel.SearchText, StringComparison.Ordinal))
        {
            return;
        }

        ViewModel.NoteTypedTerm(box.Text);
    }

    /// <summary>
    /// Read the term when the box loses focus, so a requester who types and then clicks elsewhere still sees the
    /// cards without having to press Enter.
    /// </summary>
    private void OnSearchLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box)
        {
            ViewModel.NoteTypedTerm(box.Text);
        }

        _ = ViewModel.SearchOnFocusLostAsync();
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
    /// Choosing a match is the acceptance: the row the requester pressed names the part the request is about.
    /// </summary>
    private void OnPartClicked(object sender, RoutedEventArgs e)
        => _ = ViewModel.SelectPartFromItemAsync((sender as FrameworkElement)?.DataContext);
}
