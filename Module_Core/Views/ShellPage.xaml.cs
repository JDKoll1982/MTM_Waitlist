using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.ViewModels;

using MTM_Waitlist.Services;


namespace MTM_Waitlist.Module_Core.Views;

/// <summary>
/// The application's shell: its navigation view, the frame every page is drawn in, and the title bar.
/// </summary>
/// <remarks>
/// The page names the shell's events and nothing else. What each event does — which page to open first, what the header
/// shows for the page that arrived, what a click on an option means, and how a sign-out that failed is stated — is
/// <see cref="ShellChrome"/>'s and <see cref="ShellViewModel"/>'s, so the same answers are reachable without a window.
/// </remarks>
public sealed partial class ShellPage : Page
{
    private readonly ShellChrome _chrome;

    public ShellViewModel ViewModel
    {
        get;
    }

    public ShellPage(ShellViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        _chrome = new ShellChrome(
            this,
            AppTitleBar,
            AppTitleBarText,
            TitleBarRightPaddingColumn,
            NavigationViewControl,
            NavigationFrame,
            ViewModel.NavigationService,
            TitleBarSearchBox,
            Resources);

        ViewModel.NavigationService.Frame = NavigationFrame;
        ViewModel.NavigationViewService.Initialize(NavigationViewControl);

        // The frame no longer activates the page, so it raises no navigation event of its own: the navigation
        // service raises one once the page it resolved from the container has finished loading.
        ViewModel.NavigationService.Navigated += NavigationService_Navigated;
    }

    private void OnLoaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        ViewModel.RefreshUserInfo();
        SyncWaitlistHeaderControls();
        _chrome.ApplySettingsItemSizing();
        _chrome.OpenFirstPageWhenEmpty();
        _chrome.ApplyTitleBar(RequestedTheme);

        // Registered here rather than in the constructor, because the shell is loaded again each time it is shown.
        Unloaded += ShellPage_Unloaded;
    }

    private void ShellPage_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.NavigationService.Navigated -= NavigationService_Navigated;
        _chrome.DetachTitleBar();
    }

    private void NavigationService_Navigated(object sender, NavigationCompletedEventArgs e) => SyncWaitlistHeaderControls();

    private void SyncWaitlistHeaderControls() => _chrome.SyncHeaderControls(ViewModel, NavigationFrame.GetPageViewModel());

    private void LocalWorkCentersToggle_Toggled(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        _chrome.ApplyLocalWorkCentersToggle(NavigationFrame.GetPageViewModel(), sender);

    /// <summary>
    /// Rebuilds the facility flyout's cards as it opens, so the building in effect is never among them (FR-022).
    /// </summary>
    private void FacilityFlyout_Opening(object? sender, object e) => ViewModel.RefreshBuildingCards();

    /// <summary>Chooses the building whose card was clicked, which is the same choice the drop-down used to make.</summary>
    private void FacilityCard_Click(object sender, ItemClickEventArgs e) => _chrome.SelectBuildingFrom(ViewModel, e.ClickedItem);

    /// <summary>
    /// Marks the order the viewer is currently using. The options live in the shell's own header template, so their tick
    /// is set here when the menu opens rather than by a binding into that template.
    /// </summary>
    private void SortOrderFlyout_Opening(object? sender, object e) => _chrome.MarkSortOrderOptions(ViewModel, sender);

    private void SortOrderItem_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        _chrome.ApplySortOrderFrom(ViewModel, sender, NavigationFrame.GetPageViewModel());

    /// <summary>
    /// Signs out from the badge (FR-011). The view model hands the work to the sign-out service, which ends the session
    /// in the store and this process's identity, launches a replacement instance and exits this one — so a successful
    /// sign-out never comes back here.
    /// </summary>
    private async void SignOutItem_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) => await _chrome.SignOutAsync(ViewModel);

    private void TitleBarSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        _chrome.ApplySearchTyping(NavigationFrame.GetPageViewModel(), args, sender.Text);

    private void TitleBarSearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args) =>
        _chrome.ApplyChosenSuggestion(args.SelectedItem);

    private void TitleBarSearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
        _chrome.SubmitSearch(NavigationFrame.GetPageViewModel(), args);

    private void NavigationViewControl_DisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args) =>
        _chrome.UpdateTitleBarForDisplayMode(sender);

}
