using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using MTM_Waitlist.GenericRequest.ViewModels;

using Windows.System;

namespace MTM_Waitlist.GenericRequest.Views;

public sealed partial class GenericRequestItemPage : Page
{
    public GenericRequestItemPage(GenericRequestItemViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += async (_, _) => await ViewModel.LoadAsync();
    }

    public GenericRequestItemViewModel ViewModel { get; }

    /// <summary>
    /// A click on a card chooses it and, when the step may move on, leaves it; the view model decides whether it may.
    /// </summary>
    private void ItemGridView_ItemClick(object sender, ItemClickEventArgs e) => ViewModel.SelectFromItem(e.ClickedItem);

    /// <summary>
    /// Enter in the answer box is the answer: a description is the whole request, so it leaves for the review step
    /// instead of waiting for the button (owner direction, 2026-12-11). An answer too short to be one is left alone,
    /// and the note under the box says why.
    /// </summary>
    private void OnAnswerKeyDown(object sender, KeyRoutedEventArgs e)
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
}

