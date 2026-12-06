using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.GenericRequest.ViewModels;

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
}

