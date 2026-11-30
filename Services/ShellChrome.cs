using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Shared.Dialogs;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Startup.Services;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.ViewModels;
using MTM_Waitlist.ViewModels;

using Windows.System;

namespace MTM_Waitlist.Services;

/// <summary>
/// The shell's own chrome: its title bar, its keyboard accelerators, the item it opens first, and the header controls
/// that follow the page on screen.
/// </summary>
/// <remarks>
/// <para>
/// The shell page keeps the markup and the event wiring; what it would otherwise work out for itself — whether the title
/// bar is there, which page to open, what the header shows for the page that arrived, and what a click on an option
/// means — is decided here, where a driven run and a test can reach it without the window.
/// </para>
/// <para>
/// A custom title bar is required for full window theme and Mica support, and the two accelerators are the shell's own:
/// Back on Alt+Left, and GoBack on its own key.
/// </para>
/// </remarks>
internal sealed class ShellChrome
{
    private readonly Page _page;
    private readonly Grid? _titleBar;
    private readonly TextBlock? _titleText;
    private readonly NavigationView _navigationView;
    private readonly Frame _frame;
    private readonly INavigationService _navigationService;
    private readonly AutoSuggestBox _searchBox;

    /// <summary>Creates the chrome over the elements the shell declares.</summary>
    /// <param name="page">The shell page, which carries the accelerators.</param>
    /// <param name="titleBar">The title bar element, or null when the markup did not provide one.</param>
    /// <param name="titleText">The title text, or null when the markup did not provide one.</param>
    /// <param name="navigationView">The shell's navigation view.</param>
    /// <param name="frame">The navigation frame.</param>
    /// <param name="navigationService">The application's navigation service.</param>
    /// <param name="searchBox">The title bar's search box.</param>
    /// <param name="resources">The page's own resources, where the item label size is declared.</param>
    public ShellChrome(
        Page page,
        Grid? titleBar,
        TextBlock? titleText,
        NavigationView navigationView,
        Frame frame,
        INavigationService navigationService,
        AutoSuggestBox searchBox,
        ResourceDictionary resources)
    {
        _page = page ?? throw new ArgumentNullException(nameof(page));
        _titleBar = titleBar;
        _titleText = titleText;
        _navigationView = navigationView ?? throw new ArgumentNullException(nameof(navigationView));
        _frame = frame ?? throw new ArgumentNullException(nameof(frame));
        _navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        _searchBox = searchBox ?? throw new ArgumentNullException(nameof(searchBox));
        Resources = resources ?? throw new ArgumentNullException(nameof(resources));
    }

    /// <summary>The page's own resources, where the navigation item's label size is declared.</summary>
    public ResourceDictionary Resources { get; }

    /// <summary>
    /// Applies the custom title bar, names it, and adds the shell's two accelerators. A shell without those elements
    /// keeps working: the title bar is the only thing that is skipped.
    /// </summary>
    /// <param name="requestedTheme">The theme the window is drawn in.</param>
    public void ApplyTitleBar(ElementTheme requestedTheme)
    {
        if (_titleBar is null || _titleText is null || App.MainWindow is null)
        {
            AppLog.Info("ShellPage", "Title bar elements were unavailable on load.");
            return;
        }

        App.MainWindow.ExtendsContentIntoTitleBar = true;
        App.MainWindow.SetTitleBar(_titleBar);
        App.AppTitlebar = _titleText as UIElement;
        _titleText.Text = "AppDisplayName".GetLocalized();
        TitleBarHelper.UpdateTitleBar(App.MainWindow, requestedTheme);

        var backByMenuKey = BuildKeyboardAccelerator(VirtualKey.Left, VirtualKeyModifiers.Menu);
        backByMenuKey.Invoked += OnKeyboardAcceleratorInvoked;
        _page.KeyboardAccelerators.Add(backByMenuKey);

        var backByShellKey = BuildKeyboardAccelerator(VirtualKey.GoBack);
        backByShellKey.Invoked += OnKeyboardAcceleratorInvoked;
        _page.KeyboardAccelerators.Add(backByShellKey);
    }

    /// <summary>
    /// Opens the shell's first page when the shell appears and nothing is on screen yet, which is the waitlist.
    /// </summary>
    /// <remarks>
    /// Nothing selects a navigation item on the shell's behalf: a <c>NavigationView</c> starts with no item selected and
    /// this page navigates only when somebody invokes one, so without this the frame stays empty. The guard leaves a
    /// shell that is already showing something alone, so a shell that is loaded twice does not throw away the page the
    /// person is on. The first menu item is the waitlist on purpose: the order in the markup decides it, rather than a
    /// page named here a second time.
    /// </remarks>
    public void OpenFirstPageWhenEmpty()
    {
        if (_frame.Content is not null
            || _navigationView.MenuItems.Count == 0
            || _navigationView.MenuItems[0] is not NavigationViewItem first
            || NavigationHelper.GetNavigateTo(first) is not { Length: > 0 } firstPageKey)
        {
            return;
        }

        _navigationView.SelectedItem = first;
        _navigationService.NavigateTo(firstPageKey);
    }

    /// <summary>
    /// Gives the control's own Settings entry the same label size as the items the page declares.
    /// </summary>
    /// <remarks>
    /// The settings entry is generated by the control rather than written in the page, so its font size cannot be set in
    /// XAML. Its icon and its row height need nothing here: both are theme resources the item template reads.
    /// </remarks>
    public void ApplySettingsItemSizing()
    {
        if (_navigationView.SettingsItem is NavigationViewItem settingsItem &&
            Resources["ShellNavItemFontSize"] is double labelSize)
        {
            settingsItem.FontSize = labelSize;
        }
    }

    /// <summary>
    /// Keeps the header controls in step with the page on screen: the waitlist's filter and sort controls belong to the
    /// waitlist, and any other page shows neither.
    /// </summary>
    /// <param name="viewModel">The shell's own state.</param>
    /// <param name="pageViewModel">The view model of the page that is now on screen.</param>
    public void SyncHeaderControls(ShellViewModel viewModel, object? pageViewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        if (pageViewModel is WaitlistViewViewModel waitlistViewModel)
        {
            // The Local Work Centers filter applies only while the Waitlist (list) view is active; keep its toggle in
            // sync with the active view model's filter state, and show the sort control on the order the list resolved.
            viewModel.SetWaitlistHeaderControls(waitlistViewModel.ShowLocalWorkCentersOnly, waitlistViewModel.SortOrder);
            return;
        }

        viewModel.HideWaitlistHeaderControls();
        _searchBox.Text = string.Empty;
        _searchBox.ItemsSource = null;
    }

    /// <summary>Takes the local-work-centers switch's own state for the waitlist that is on screen.</summary>
    /// <param name="pageViewModel">The view model of the page on screen.</param>
    /// <param name="sender">The switch that moved.</param>
    public void ApplyLocalWorkCentersToggle(object? pageViewModel, object? sender)
    {
        if (pageViewModel is WaitlistViewViewModel waitlistViewModel && sender is ToggleSwitch toggle)
        {
            waitlistViewModel.ShowLocalWorkCentersOnly = toggle.IsOn;
        }
    }

    /// <summary>Chooses the building whose card was clicked, which is the same choice the drop-down used to make.</summary>
    /// <param name="viewModel">The shell's own state.</param>
    /// <param name="clickedItem">The item the flyout reported as clicked.</param>
    public void SelectBuildingFrom(ShellViewModel viewModel, object? clickedItem)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        if (clickedItem is BuildingCardOption card)
        {
            viewModel.SelectBuilding(card.Building);
        }
    }

    /// <summary>
    /// Marks the order the viewer is currently using. The options live in the shell's own header template, so their tick
    /// is set here when the menu opens rather than by a binding into that template.
    /// </summary>
    /// <param name="viewModel">The shell's own state.</param>
    /// <param name="sender">The flyout that is opening.</param>
    public void MarkSortOrderOptions(ShellViewModel viewModel, object? sender)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        if (sender is not MenuFlyout flyout)
        {
            return;
        }

        foreach (var item in flyout.Items.OfType<RadioMenuFlyoutItem>())
        {
            // The tag is the order key the option stands for; the service normalizes it, so an option whose tag no
            // longer names a key simply never shows as the current choice.
            item.IsChecked = string.Equals((string?)item.Tag, viewModel.SelectedSortOrder, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Applies the order the viewer picked, to the shell and to the list they are looking at, without re-reading the store.
    /// </summary>
    /// <param name="viewModel">The shell's own state.</param>
    /// <param name="sender">The menu item that was clicked.</param>
    /// <param name="pageViewModel">The view model of the page on screen.</param>
    public void ApplySortOrderFrom(ShellViewModel viewModel, object? sender, object? pageViewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        if (sender is not RadioMenuFlyoutItem item || item.Tag is not string sortOrder)
        {
            return;
        }

        viewModel.ApplySortOrder(sortOrder);

        if (pageViewModel is WaitlistViewViewModel waitlistViewModel)
        {
            waitlistViewModel.ApplySortOrder(viewModel.SelectedSortOrder);
        }
    }

    /// <summary>
    /// Signs out from the badge, and states a failure rather than leaving the person apparently signed in.
    /// </summary>
    /// <remarks>
    /// A successful sign-out launches a replacement instance and exits this one, so it never comes back here. A session
    /// that could not be ended, or a relaunch that could not be performed, is reported in plain language.
    /// </remarks>
    /// <param name="viewModel">The shell's own state.</param>
    /// <returns>A task that completes when the sign-out has ended or its failure has been read.</returns>
    public async Task SignOutAsync(ShellViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        SignOutOutcome result;
        try
        {
            result = await viewModel.SignOutAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Error("ShellPage", ex, "Signing out failed before the application could be relaunched.");
            result = SignOutOutcome.Refused(SignOutService.ResolveRestartFailedMessage());
        }

        if (result.Succeeded)
        {
            // The replacement instance is already running and this process is exiting.
            return;
        }

        await AppDialogs.AskAsync(new MessageDialogRequest
        {
            Kind = MessageKind.Acknowledge,
            Title = "Shell_SignOut_Failed.Title".GetLocalized(),
            Message = result.Message,
            CancelLabel = "Shell_SignOut.Close".GetLocalized(),
        }).ConfigureAwait(true);
    }

    /// <summary>Fills the search box's suggestions from the waitlist that is on screen, as the reader types.</summary>
    /// <param name="pageViewModel">The view model of the page on screen.</param>
    /// <param name="args">The box's own report of the change.</param>
    /// <param name="text">What the box holds now.</param>
    public void ApplySearchTyping(object? pageViewModel, AutoSuggestBoxTextChangedEventArgs args, string text)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        if (pageViewModel is not WaitlistViewViewModel viewModel)
        {
            _searchBox.ItemsSource = null;
            return;
        }

        viewModel.UpdateSearchSuggestions(text);
        _searchBox.ItemsSource = viewModel.SearchSuggestions;
    }

    /// <summary>Puts a chosen order's own title in the box.</summary>
    /// <param name="selectedItem">The suggestion the box reported as chosen.</param>
    public void ApplyChosenSuggestion(object? selectedItem) =>
        _searchBox.Text = selectedItem is SampleOrder order ? order.Title : _searchBox.Text;

    /// <summary>Opens the order the reader settled on.</summary>
    /// <param name="pageViewModel">The view model of the page on screen.</param>
    /// <param name="args">The box's own report of the submission.</param>
    public void SubmitSearch(object? pageViewModel, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (pageViewModel is WaitlistViewViewModel viewModel)
        {
            viewModel.SubmitSearch(args.QueryText, args.ChosenSuggestion as SampleOrder);
        }
    }

    /// <summary>Keeps the title bar's own margin in step with how the navigation pane is displayed.</summary>
    /// <param name="sender">The navigation view whose display mode changed.</param>
    public void UpdateTitleBarForDisplayMode(NavigationView sender)
    {
        ArgumentNullException.ThrowIfNull(sender);

        if (_titleBar is null)
        {
            return;
        }

        _titleBar.Margin = new Thickness
        {
            Left = sender.CompactPaneLength * (sender.DisplayMode == NavigationViewDisplayMode.Minimal ? 2 : 1),
            Top = _titleBar.Margin.Top,
            Right = _titleBar.Margin.Right,
            Bottom = _titleBar.Margin.Bottom,
        };
    }

    /// <summary>Back goes back where there is somewhere to go back to, and the key is claimed when it did.</summary>
    private void OnKeyboardAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        args.Handled = _navigationService.GoBack();

    private static KeyboardAccelerator BuildKeyboardAccelerator(VirtualKey key, VirtualKeyModifiers? modifiers = null)
    {
        var keyboardAccelerator = new KeyboardAccelerator { Key = key };

        if (modifiers.HasValue)
        {
            keyboardAccelerator.Modifiers = modifiers.Value;
        }

        return keyboardAccelerator;
    }
}
