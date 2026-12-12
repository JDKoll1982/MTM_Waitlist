using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.GenericRequest.ViewModels;
using MTM_Waitlist.Module_Core.Helpers;

using Windows.ApplicationModel.DataTransfer;

namespace MTM_Waitlist.GenericRequest.Views;

public sealed partial class GenericRequestSummaryPage : Page
{
    public GenericRequestSummaryPage(GenericRequestSummaryViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += async (_, _) => await ViewModel.LoadAsync();
    }

    public GenericRequestSummaryViewModel ViewModel { get; }

    /// <summary>
    /// Copy the answer beside the button. The button is only drawn on a value that is worth carrying to another
    /// screen — today the part number — so this copies the row's own text rather than anything the page decides.
    /// </summary>
    private void OnCopyValueClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || element.Tag is not string value || value.Length == 0)
        {
            return;
        }

        try
        {
            var package = new DataPackage();
            package.SetText(value);
            Clipboard.SetContent(package);
        }
        catch (Exception exception)
        {
            // A clipboard the system is holding open is not a reason to end the request; the value is still on
            // screen for the requester to read or write down.
            AppLog.Error("GenericRequestSummary", exception, "The reviewed value could not be put on the clipboard.");
        }
    }
}
