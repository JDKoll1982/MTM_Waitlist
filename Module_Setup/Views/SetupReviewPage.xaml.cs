using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Setup.ViewModels;
using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Setup.Views;

public sealed partial class SetupReviewPage : Page
{
    public SetupReviewViewModel ViewModel { get; }

    public SetupReviewPage()
    {
        ViewModel = App.GetService<SetupReviewViewModel>();
        InitializeComponent();
    }

    /// <summary>
    /// Opens the locations window the waitlist cards use for the part whose Location reads "Multiple" — the same
    /// window, so the locations and quantities shown here are the ones a handler sees on the floor's cards.
    /// </summary>
    private async void OnSubordinateLocationsClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if ((sender as Microsoft.UI.Xaml.FrameworkElement)?.Tag is string partNumber && !string.IsNullOrWhiteSpace(partNumber))
        {
            await PartStockWindow.ShowAsync(App.MainWindow, partNumber);
        }
    }
}