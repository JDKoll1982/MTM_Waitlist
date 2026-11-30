using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Settings.ViewModels;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Settings.Views;

/// <summary>
/// The permissions page (FR-063 to FR-074).
/// </summary>
/// <remarks>
/// The page holds no rule of its own: what may be changed, what is locked and what is pending all come from the
/// view model, and a save is confirmed in the reader's words before anything is written (FR-067).
/// </remarks>
public sealed partial class PermissionsPage : Page
{
    public PermissionsViewModel ViewModel
    {
        get;
    }

    public PermissionsPage()
    {
        AppLog.Info("PermissionsPage", "Constructor started.");
        ViewModel = App.GetService<PermissionsViewModel>();
        InitializeComponent();
        AppLog.Info("PermissionsPage", "Constructor completed.");
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => ViewModel.GoBackCommand.Execute(null);

    /// <summary>A person's name opens their own page, which is where their account is changed (FR-077).</summary>
    private void OnPersonLinkClick(object sender, RoutedEventArgs e) =>
        ViewModel.OpenPersonFrom((sender as FrameworkElement)?.Tag);

    /// <summary>
    /// One person's unsaved changes, written in one call once the reader has confirmed what changes and for whom.
    /// </summary>
    private async void OnSaveRowClick(object sender, RoutedEventArgs e) =>
        await ViewModel.SaveRowWithConfirmationAsync((sender as FrameworkElement)?.Tag, AppDialogs.AskForActAsync);
}
