using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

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
    /// The finished-product card is the only card a click has to act on: choosing any other card is the grid's own
    /// selection, but this one names no item, so clicking it opens the page that asks which kind it is.
    /// </summary>
    private void ItemGridView_ItemClick(object sender, ItemClickEventArgs e) => ViewModel.OpenFinishedProductChooserFor(e.ClickedItem);

    /// <summary>
    /// A double tap on the card already chosen is the shortcut past the Continue button; the view model decides
    /// whether the step may move on at all.
    /// </summary>
    private void ItemGridView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        ViewModel.AdvanceFromDoubleTap((e.OriginalSource as FrameworkElement)?.DataContext);
}
