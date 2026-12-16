using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Settings.ViewModels;

namespace MTM_Waitlist.Module_Settings.Views;

public sealed partial class OperationsSettingsPage : Page
{
    public SettingsViewModel ViewModel
    {
        get;
    }

    public OperationsSettingsPage()
    {
        AppLog.Info("OperationsSettingsPage", "Constructor started.");
        ViewModel = App.GetService<SettingsViewModel>();
        InitializeComponent();
        AppLog.Info("OperationsSettingsPage", "Constructor completed.");
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        SettingsSectionNavigator.BringIntoView(this, e.Parameter);
    }

    private void OnLinkedDunnageSourceSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        ViewModel.LinkedDunnageItems.SelectSource(args.SelectedItem as DunnageLinkPartOption);
    }

    private void OnLinkedDunnageSourceQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (args.ChosenSuggestion is DunnageLinkPartOption chosen)
        {
            ViewModel.LinkedDunnageItems.SelectSource(chosen);
            return;
        }

        ViewModel.LinkedDunnageItems.SubmitSourceQuery(args.QueryText);
    }
}
