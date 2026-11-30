using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.ViewModels;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Setup.Views;

/// <summary>
/// The dunnage-type step: which dunnage type a part and sequence pair gets, and which scrap type it is counted as.
/// </summary>
/// <remarks>
/// The page holds no rule of its own. What a pair already carries, what clearing it means, what the Continue gate
/// requires and what a scrap type is accepted as all come from the view model; the page names the question that needs
/// a window and hands the answer back.
/// </remarks>
public sealed partial class SetupDunnageTypePage : Page
{
    public SetupDunnageTypeViewModel ViewModel { get; }

    public SetupDunnageTypePage()
    {
        AppLog.Info("SetupDunnageTypePage", "Page constructor started.");
        ViewModel = App.GetService<SetupDunnageTypeViewModel>();
        InitializeComponent();
        AppLog.Info("SetupDunnageTypePage", "Page constructor completed.");
    }

    private async void OnClearAllForPairClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        await ViewModel.ClearAllForPairWithConfirmationAsync(AppDialogs.AskForActAsync);

    private async void OnAddScrapTypeClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        ViewModel.AddScrapTypeFromText(await ScrapTypePrompt.ShowAsync(AppDialogs.Owner));
}
