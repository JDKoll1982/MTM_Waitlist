using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using MTM_Waitlist.GenericRequest.ViewModels;

using Windows.System;

namespace MTM_Waitlist.GenericRequest.Views;

public sealed partial class GenericRequestCategoryPage : Page
{
    public GenericRequestCategoryPage(GenericRequestCategoryViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            await ViewModel.LoadAsync();
            FocusDescription();
        };
    }

    public GenericRequestCategoryViewModel ViewModel { get; }

    /// <summary>
    /// Choose the category whose card was clicked, the way the work center step's cards choose a work center.
    /// </summary>
    /// <remarks>
    /// The click is handled here rather than through the grid's selection because the card carries the choice: the
    /// accent outline follows the card's own flag, and a second click on the same card still reads as a choice.
    /// </remarks>
    private void CategoryGridView_ItemClick(object sender, ItemClickEventArgs e)
    {
        ViewModel.SelectFromItem(e.ClickedItem);

        // The Other category asks its question on the click, so the caret goes there rather than making the requester
        // click the box as well.
        FocusDescription();
    }

    /// <summary>
    /// Enter in the description is the description: the Other category is that text and nothing else, so it leaves for
    /// the review step instead of waiting for the button (owner direction, 2026-12-11).
    /// </summary>
    private void OnDescriptionKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || sender is not TextBox)
        {
            return;
        }

        if (!ViewModel.ContinueCommand.CanExecute(null))
        {
            return;
        }

        e.Handled = true;
        ViewModel.ContinueCommand.Execute(null);
    }

    /// <summary>
    /// A returned-to step that already asks its question starts with the caret in the box, so the description can be
    /// corrected without clicking first.
    /// </summary>
    private void FocusDescription()
    {
        if (ViewModel.QuestionVisibility == Visibility.Visible)
        {
            DescriptionBox.Focus(FocusState.Programmatic);
        }
    }
}
