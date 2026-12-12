using System.Collections.ObjectModel;
using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Services;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Core.Permissions;
using MTM_Waitlist.Module_Core.Views;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Views;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.Views;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Startup.Services;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.Views;

using Windows.UI;

namespace MTM_Waitlist.ViewModels;

public partial class ShellViewModel : ObservableRecipient
{
    private readonly IBuildingSelectionService _buildingSelectionService;
    private readonly IWaitlistSortPreferenceService _sortPreferenceService;
    private readonly SignOutService _signOutService;
    private readonly IGenericRequestNavigator _genericRequestNavigator;
    private readonly SetupWorkflowState _setupWorkflowState;
    private readonly IPersonIdentity _personIdentity;
    private Type? _currentPageType;
    private bool _isWaitlistPageActive;

    private static readonly string[] s_setupStepLabelKeys =
    {
        "Setup_Header.Step1",
        "Setup_Header.Step2",
        "Setup_Header.Step3",
        "Setup_Header.Step4",
        "Setup_Header.Step5",
        "Setup_Header.Step6",
        "Setup_Header.Step7",
    };

    private static readonly string[] s_setupStepLabelFallbacks =
    {
        "Work Station",
        "Work Order",
        "Part",
        "Operation",
        "Dunnage & Scrap",
        "Review",
        "Result",
    };

    // Six steps, not seven: the wizard has one review step, and the confirmation step is it.
    private static readonly string[] s_newRequestStepLabelKeys =
    {
        "NewRequest_Header.Step1",
        "NewRequest_Header.Step2",
        "NewRequest_Header.Step3",
        "NewRequest_Header.Step4",
        "NewRequest_Header.Step5",
        "NewRequest_Header.Step6",
    };

    private static readonly string[] s_newRequestStepLabelFallbacks =
    {
        "Work Center",
        "Category",
        "Item",
        "Details",
        "Confirm",
        "Complete",
    };

    [ObservableProperty]
    public partial bool IsBackEnabled
    {
        get; set;
    }

    [ObservableProperty]
    public partial object? Selected
    {
        get; set;
    }

    [ObservableProperty]
    public partial string? SelectedBuilding
    {
        get; set;
    }

    [ObservableProperty]
    public partial string HeaderText
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial bool IsHeaderProgressVisible
    {
        get; set;
    }

    /// <summary>True while the Waitlist (list) page is the active view, so the header's list controls are shown.</summary>
    [ObservableProperty]
    public partial bool IsWaitlistHeaderControlsVisible
    {
        get; set;
    }

    /// <summary>Header Local Work Centers filter state (kept in sync with the active Waitlist view model).</summary>
    [ObservableProperty]
    public partial bool ShowLocalWorkCentersOnly
    {
        get; set;
    }

    /// <summary>Label text reflecting the current filter: "Local Work Centers" when filtering, else "All Requests".</summary>
    public string LocalWorkCentersFilterLabel => (ShowLocalWorkCentersOnly
        ? "Shell_LocalWorkCentersFilter_On.Label"
        : "Shell_LocalWorkCentersFilter_Off.Label").GetLocalized();

    /// <summary>The switch's accessible name, so it says what it narrows rather than what it is.</summary>
    public string LocalWorkCentersFilterAutomationName => "Shell_LocalWorkCentersFilter_AutomationProperties.Name".GetLocalized();

    partial void OnShowLocalWorkCentersOnlyChanged(bool value) => OnPropertyChanged(nameof(LocalWorkCentersFilterLabel));

    /// <summary>
    /// The order the list is currently shown in, as one of the five <see cref="WaitlistSortOrder"/> keys
    /// (FR-011). It starts at the default the list itself starts at, and picks up the viewer's remembered
    /// choice from the list when that screen comes up.
    /// </summary>
    [ObservableProperty]
    public partial string SelectedSortOrder
    {
        get; set;
    } = WaitlistSortOrder.MostUrgent;

    /// <summary>Label of the control itself (FR-022).</summary>
    public string SortOrderLabel => "Shell_SortOrder.Label".GetLocalized();

    /// <summary>
    /// The five orders the control offers, in the order it offers them, each resolved through the resource
    /// mechanism (FR-011, FR-022).
    /// </summary>
    public string SortOrderMostUrgentLabel => "Shell_SortOrder.MostUrgent".GetLocalized();

    public string SortOrderLongestWaitingLabel => "Shell_SortOrder.LongestWaiting".GetLocalized();

    public string SortOrderPressLabel => "Shell_SortOrder.Press".GetLocalized();

    public string SortOrderRequestedByLabel => "Shell_SortOrder.RequestedBy".GetLocalized();

    public string SortOrderStatusLabel => "Shell_SortOrder.Status".GetLocalized();

    /// <summary>
    /// Applies the order the viewer just chose and remembers it for them (FR-011). The list itself is told by
    /// the shell page, because it is the page that holds the active waitlist view model.
    /// </summary>
    public void ApplySortOrder(string? sortOrder)
    {
        var normalized = WaitlistSortOrder.Normalize(sortOrder);
        if (string.Equals(SelectedSortOrder, normalized, StringComparison.Ordinal))
        {
            return;
        }

        SelectedSortOrder = normalized;
        _ = PersistSortOrderAsync(normalized);
    }

    /// <summary>
    /// Shows the order the list resolved for this viewer without writing it back — used when the list reports
    /// the choice it read, so the control opens on the option that is actually in force.
    /// </summary>
    public void SyncSortOrder(string? sortOrder)
    {
        var normalized = WaitlistSortOrder.Normalize(sortOrder);
        if (!string.Equals(SelectedSortOrder, normalized, StringComparison.Ordinal))
        {
            SelectedSortOrder = normalized;
        }
    }

    /// <summary>
    /// Shows the list's own header controls for the waitlist that has just arrived: its filter state, and the order it
    /// resolved (FR-011).
    /// </summary>
    /// <param name="showLocalWorkCentersOnly">The filter the list resolved for this viewer.</param>
    /// <param name="sortOrder">The order the list resolved for this viewer.</param>
    public void SetWaitlistHeaderControls(bool showLocalWorkCentersOnly, string? sortOrder)
    {
        IsWaitlistHeaderControlsVisible = true;
        ShowLocalWorkCentersOnly = showLocalWorkCentersOnly;
        SyncSortOrder(sortOrder);
    }

    /// <summary>Hides the list's header controls for any other page, which has neither of them.</summary>
    public void HideWaitlistHeaderControls() => IsWaitlistHeaderControlsVisible = false;

    /// <summary>
    /// Remembers the choice for the viewer. A preference that cannot be written costs the viewer their choice
    /// next time, so it is reported rather than swallowed (FR-026); it never blocks the list.
    /// </summary>
    private async Task PersistSortOrderAsync(string sortOrder)
    {
        try
        {
            await _sortPreferenceService.SetSortOrderAsync(sortOrder);
        }
        catch (Exception ex)
        {
            AppLog.Error("ShellViewModel", ex, $"The sort order '{sortOrder}' could not be remembered; the list is still ordered by it.");
        }
    }

    /// <summary>
    /// Ordered steps shown in the shell header stepper while a multi-step
    /// workflow (Work Center Setup or New Request) is active.
    /// </summary>
    public ObservableCollection<HeaderStep> HeaderSteps { get; } = new();

    [ObservableProperty]
    public partial string CurrentUserDisplayName
    {
        get; set;
    } = "Not signed in";

    [ObservableProperty]
    public partial string CurrentUserRole
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string CurrentUserIconGlyph
    {
        get; set;
    } = "\uE77B";

    [ObservableProperty]
    public partial Brush CurrentUserBadgeBrush
    {
        get; set;
    } = CreateUserBadgeBrush("#FF5C5C5C");

    /// <summary>
    /// What the signed-in-user badge announces to assistive technology (FR-105): who is signed in, and that the
    /// badge is how anyone signs out.
    /// </summary>
    /// <remarks>
    /// The badge draws an icon and initials and no text, so it derives no accessible name of its own; without this
    /// it announced nothing at all.
    /// </remarks>
    public string CurrentUserAutomationName => string.IsNullOrWhiteSpace(CurrentUserDisplayName)
        ? "Current user, with sign out options"
        : $"Signed in as {CurrentUserDisplayName}, with sign out options";

    /// <summary>
    /// Keeps the badge's announceable name in step with the identity it names, so the name the person hears is
    /// never the person who signed in before them.
    /// </summary>
    partial void OnCurrentUserDisplayNameChanged(string value) => OnPropertyChanged(nameof(CurrentUserAutomationName));

    /// <summary>
    /// The label of the badge flyout's Sign out entry (FR-022, FR-033). The fallback is readable text rather
    /// than the resource key, so a missing entry never shows the person a key.
    /// </summary>
    public string SignOutLabel => ResolveShellString("Shell_SignOut.Label", "Sign out");

    /// <summary>The Sign out entry's tooltip (FR-022).</summary>
    public string SignOutTooltip => ResolveShellString("Shell_SignOut.Tooltip", "Sign out and return to the sign-in screen.");

    private static string ResolveShellString(string resourceKey, string fallback)
    {
        var localized = resourceKey.GetLocalized();
        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, resourceKey, StringComparison.Ordinal)
            ? fallback
            : localized;
    }

    public IReadOnlyList<string> Buildings => _buildingSelectionService.Buildings;

    /// <summary>
    /// The buildings the flyout offers: every building except the one in effect (FR-022), with the "every
    /// building" card last.
    /// </summary>
    /// <remarks>
    /// Rebuilt when the flyout opens rather than kept in step with every change, because the one value that
    /// decides its contents is the building in effect and that is exactly what opening the flyout is about to
    /// change. A building has no picture of its own in this application, so each card draws the one shared
    /// no-image picture: the entry is still offered and still selectable (FR-023). The last card stands for every
    /// building and is left out only when every building is already in effect, by the same rule as a building.
    /// </remarks>
    public ObservableCollection<BuildingCardOption> BuildingCards { get; } = new();

    /// <summary>Rebuilds the flyout's entries, leaving out the choice currently in effect.</summary>
    public void RefreshBuildingCards()
    {
        var current = SelectedBuilding;

        BuildingCards.Clear();

        foreach (var building in Buildings.Where(building =>
                     !string.IsNullOrWhiteSpace(building)
                     && !string.Equals(building, current, StringComparison.OrdinalIgnoreCase)))
        {
            BuildingCards.Add(new BuildingCardOption(building, "ShellPage_FacilityCard"));
        }

        if (!BuildingScope.IsAllBuildings(current))
        {
            BuildingCards.Add(BuildingCardOption.ForAllBuildings("ShellPage_FacilityCard"));
        }
    }

    /// <summary>Chooses a building from the flyout.</summary>
    /// <param name="building">The building that was chosen. A blank one changes nothing.</param>
    public void SelectBuilding(string? building)
    {
        if (!string.IsNullOrWhiteSpace(building))
        {
            SelectedBuilding = building;
        }
    }

    public INavigationService NavigationService
    {
        get;
    }

    public INavigationViewService NavigationViewService
    {
        get;
    }

    public ShellViewModel(
        INavigationService navigationService,
        INavigationViewService navigationViewService,
        IBuildingSelectionService buildingSelectionService,
        SetupWorkflowState setupWorkflowState,
        IPersonIdentity personIdentity,
        IWaitlistSortPreferenceService sortPreferenceService,
        SignOutService signOutService,
        IGenericRequestNavigator genericRequestNavigator)
    {
        ArgumentNullException.ThrowIfNull(navigationService);
        ArgumentNullException.ThrowIfNull(navigationViewService);
        ArgumentNullException.ThrowIfNull(buildingSelectionService);
        ArgumentNullException.ThrowIfNull(setupWorkflowState);
        ArgumentNullException.ThrowIfNull(personIdentity);
        ArgumentNullException.ThrowIfNull(sortPreferenceService);
        ArgumentNullException.ThrowIfNull(signOutService);
        ArgumentNullException.ThrowIfNull(genericRequestNavigator);

        NavigationService = navigationService;
        NavigationService.Navigated += OnNavigated;
        NavigationViewService = navigationViewService;
        _buildingSelectionService = buildingSelectionService;
        _sortPreferenceService = sortPreferenceService;
        _signOutService = signOutService;
        _genericRequestNavigator = genericRequestNavigator;
        _setupWorkflowState = setupWorkflowState;
        _setupWorkflowState.PropertyChanged += OnSetupWorkflowStateChanged;
        _personIdentity = personIdentity;
        SelectedBuilding = _buildingSelectionService.SelectedBuilding;
        _buildingSelectionService.BuildingChanged += OnBuildingSelectionChanged;
        _buildingSelectionService.BuildingsChanged += OnBuildingsChanged;
        RefreshBuildingCards();
        HeaderText = "MTM Waitlist";
        RefreshUserInfo();

        // The list and this computer's own building are read once as the shell opens, so the session starts on the
        // building this workstation was set up in rather than on a name written in code. The read answers through
        // the events above when it arrives, which is why nothing here waits for it.
        _ = _buildingSelectionService.InitializeAsync();
    }

    /// <summary>
    /// Signs out from the badge (FR-011): the service ends the session in the store, ends this process's identity,
    /// relaunches the application and exits this process, so the person lands back at the sign-in screen. The
    /// badge's displayed name is deliberately <b>not</b> touched here — blanking it while the session persists is
    /// exactly what FR-011 rules out, and it is the service, not this method, that ends the session.
    /// </summary>
    /// <returns>
    /// The outcome, so the view can tell the person when the session could not be ended or the relaunch could
    /// not be performed, rather than leaving them apparently signed in (FR-011).
    /// </returns>
    public Task<SignOutOutcome> SignOutAsync(CancellationToken cancellationToken = default)
    {
        // The replacement instance is started by the service; when it succeeds this process is on its way out.
        return _signOutService.SignOutAsync(cancellationToken);
    }

    public void RefreshUserInfo()
    {
        CurrentUserDisplayName = string.IsNullOrWhiteSpace(_personIdentity.SignInName)
            ? "Not signed in"
            : _personIdentity.SignInName;
        CurrentUserRole = _personIdentity.CurrentRoleCode;
        var userPresentation = GetUserPresentation(_personIdentity.CurrentRoleCode);
        CurrentUserIconGlyph = userPresentation.Glyph;
        CurrentUserBadgeBrush = CreateUserBadgeBrush(userPresentation.ColorHex);
    }

    private static (string Glyph, string ColorHex) GetUserPresentation(string? roleCode)
    {
        // Keyed on the role code through the one lookup, so every role the catalogue holds gets its own badge and
        // no role reaches the grey default (FR-105). The badge stays presentation: it is fixed rather than gated,
        // and it is not a permission (FR-058).
        var badge = RoleBadgeCatalog.For(roleCode);

        return (badge.Glyph, badge.ColorHex);
    }

    private static SolidColorBrush CreateUserBadgeBrush(string colorHex)
    {
        var hex = colorHex.TrimStart('#');
        var alpha = byte.Parse(hex[..2], System.Globalization.NumberStyles.HexNumber);
        var red = byte.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber);
        var green = byte.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber);
        var blue = byte.Parse(hex.Substring(6, 2), System.Globalization.NumberStyles.HexNumber);
        return new SolidColorBrush(Color.FromArgb(alpha, red, green, blue));
    }

    private void OnNavigated(object sender, NavigationCompletedEventArgs e)
    {
        _currentPageType = e.SourcePageType;
        IsBackEnabled = NavigationService.CanGoBack;
        IsWaitlistHeaderControlsVisible = e.SourcePageType == typeof(WaitlistViewPage);

        if (e.SourcePageType == typeof(WaitlistViewDetailPage))
        {
            _isWaitlistPageActive = false;
            Selected = null;
            UpdateWaitlistDetailHeader();
            HideHeaderProgress();
            return;
        }

        _isWaitlistPageActive = e.SourcePageType == typeof(WaitlistViewPage);

        if (_isWaitlistPageActive)
        {
            Selected = NavigationViewService.GetSelectedItem(e.SourcePageType);
            UpdateWaitlistHeader();
            HideHeaderProgress();
            return;
        }

        if (e.SourcePageType == typeof(SettingsPage))
        {
            AppLog.Info("ShellViewModel", "Settings page navigated to.");
            Selected = NavigationViewService.SettingsItem;
            HeaderText = "Settings";
            HideHeaderProgress();
            return;
        }

        if (e.SourcePageType.Namespace?.StartsWith("MTM_Waitlist.Module_Setup.Views", StringComparison.Ordinal) == true)
        {
            Selected = NavigationViewService.GetSelectedItem(typeof(SetupWorkCenterPage));
            UpdateSetupHeader(e.SourcePageType);
            return;
        }

        // The generic request wizard steps through the same header bar the work-order wizard uses, over exactly the
        // steps this draft visits: the part, dunnage, scrap and die steps are only in the bar when the chosen item
        // asks for them (owner direction, 2026-12-11).
        if (IsGenericRequestPage(e.SourcePageType))
        {
            UpdateGenericRequestHeader();
            return;
        }

        // New Request wizard pages keep the shell header visible and step through a
        // changing title and progress stepper so the user always knows where they
        // are in the flow.
        if (e.SourcePageType.Namespace?.StartsWith("MTM_Waitlist.Module_Waitlist.Views", StringComparison.Ordinal) == true
            && e.SourcePageType.Name.StartsWith("NewRequest", StringComparison.Ordinal))
        {
            UpdateNewRequestHeader(e.SourcePageType);
            return;
        }

        var selectedItem = NavigationViewService.GetSelectedItem(e.SourcePageType);
        if (selectedItem != null)
        {
            Selected = selectedItem;
            if (selectedItem is ContentControl contentControl)
            {
                HeaderText = contentControl.Content?.ToString() ?? string.Empty;
            }
            else
            {
                HeaderText = string.Empty;
            }

            HideHeaderProgress();
            return;
        }

        HeaderText = string.Empty;
        HideHeaderProgress();
    }

    private void UpdateSetupHeader(Type pageType)
    {
        var (title, stepIndex) = GetSetupStep(pageType, _setupWorkflowState);
        HeaderText = title;
        UpdateHeaderProgress(s_setupStepLabelKeys, s_setupStepLabelFallbacks, stepIndex);
    }

    private void OnSetupWorkflowStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SetupWorkflowState.CurrentStep))
        {
            return;
        }

        if (_currentPageType?.Namespace?.StartsWith("MTM_Waitlist.Module_Setup.Views", StringComparison.Ordinal) != true)
        {
            return;
        }

        // The Work Order page hosts inline part/operation selection, so advancing
        // the workflow step (e.g. after a part is selected) must re-evaluate the
        // header's active step even though the page itself did not change.
        var dispatcherQueue = App.MainWindow?.DispatcherQueue;
        if (dispatcherQueue is not null)
        {
            _ = dispatcherQueue.TryEnqueue(() => UpdateSetupHeader(_currentPageType!));
        }
    }

    private void UpdateNewRequestHeader(Type pageType)
    {
        _isWaitlistPageActive = false;
        Selected = null;
        var (title, stepIndex) = GetNewRequestStep(pageType);
        HeaderText = title;
        UpdateHeaderProgress(s_newRequestStepLabelKeys, s_newRequestStepLabelFallbacks, stepIndex);
    }

    /// <summary>
    /// The short label each generic-request step wears in the header bar, and the resource key that carries it.
    /// </summary>
    /// <remarks>
    /// One entry per step rather than one per position, because the bar is built from the steps this draft will
    /// actually visit: a request whose item needs no die never shows a Die step, and the numbers on the bar are the
    /// positions in that same list.
    /// </remarks>
    private static readonly Dictionary<GenericRequestStep, (string Key, string Fallback)> s_genericStepLabels = new()
    {
        [GenericRequestStep.WorkCenter] = ("GenericRequest_Header.Step1", "Work Center"),
        [GenericRequestStep.Category] = ("GenericRequest_Header.Step2", "Category"),
        [GenericRequestStep.Item] = ("GenericRequest_Header.Step3", "Item"),
        [GenericRequestStep.Part] = ("GenericRequest_Header.Step4", "Part"),
        [GenericRequestStep.Dunnage] = ("GenericRequest_Header.Step5", "Non-Inventoried"),
        [GenericRequestStep.Scrap] = ("GenericRequest_Header.Step6", "Scrap"),
        [GenericRequestStep.Die] = ("GenericRequest_Header.Step7", "Die"),
        [GenericRequestStep.Details] = ("GenericRequest_Header.Step8", "Details"),
        [GenericRequestStep.Summary] = ("GenericRequest_Header.Step9", "Review"),
        [GenericRequestStep.Result] = ("GenericRequest_Header.Step10", "Result"),
    };

    /// <summary>
    /// Whether the page is one of the generic request wizard's screens. The dunnage step's page is hosted from
    /// <c>Module_GenericRequest</c>, so both namespaces count.
    /// </summary>
    private static bool IsGenericRequestPage(Type pageType) =>
        pageType.Namespace?.StartsWith("MTM_Waitlist.GenericRequest.Views", StringComparison.Ordinal) == true
        || pageType.Namespace?.StartsWith("MTM_Waitlist.Module_GenericRequest.Views", StringComparison.Ordinal) == true;

    /// <summary>
    /// Show where the generic request flow is, in the header bar the work-order and setup wizards already use.
    /// </summary>
    /// <remarks>
    /// The bar lists the steps this draft visits, in the order the flow rules give them, and marks the one the
    /// navigator says is on screen. Nothing here decides the flow: <see cref="GenericRequestFlowRules"/> does, and
    /// this reads the same answer the screens navigate by.
    /// </remarks>
    private void UpdateGenericRequestHeader()
    {
        _isWaitlistPageActive = false;
        Selected = null;

        var step = _genericRequestNavigator.CurrentStep;
        var order = GenericRequestFlowRules.Order(_genericRequestNavigator.Draft);
        var keys = new string[order.Count];
        var fallbacks = new string[order.Count];
        var stepIndex = 1;

        for (var position = 0; position < order.Count; position++)
        {
            var labels = s_genericStepLabels[order[position]];
            keys[position] = labels.Key;
            fallbacks[position] = labels.Fallback;

            if (order[position] == step)
            {
                stepIndex = position + 1;
            }
        }

        HeaderText = "Generic Request — " + s_genericStepLabels[step].Fallback;
        UpdateHeaderProgress(keys, fallbacks, stepIndex);
    }

    private static (string Title, int Step) GetSetupStep(Type pageType, SetupWorkflowState setupWorkflowState)
    {
        if (pageType == typeof(SetupWorkCenterPage))
        {
            return ("Work Center Setup — Select Work Station", 1);
        }

        if (pageType == typeof(SetupWorkOrderPage))
        {
            // The Work Order page hosts inline part/operation selection, so the
            // active step also depends on how far the workflow has progressed.
            return setupWorkflowState.CurrentStep >= SetupWorkflowStep.PartSelection
                ? ("Work Center Setup — Part", 3)
                : ("Work Center Setup — Work Order", 2);
        }

        if (pageType == typeof(SetupPartSelectionPage))
        {
            return ("Work Center Setup — Part", 3);
        }

        if (pageType == typeof(SetupSequenceSelectionPage))
        {
            return ("Work Center Setup — Operation", 4);
        }

        if (pageType == typeof(SetupDunnageTypePage))
        {
            return ("Work Center Setup — Dunnage & Scrap", 5);
        }

        if (pageType == typeof(SetupReviewPage))
        {
            return ("Work Center Setup — Review", 6);
        }

        if (pageType == typeof(SetupCompletionPage))
        {
            return ("Work Center Setup — Result", 7);
        }

        return ("Work Center Setup", 0);
    }

    private static (string Title, int Step) GetNewRequestStep(Type pageType)
    {
        if (pageType == typeof(NewRequestWorkCenterPage))
        {
            return ("New Request — Select Work Center", 1);
        }

        if (pageType == typeof(NewRequestJobTypePage))
        {
            return ("New Request — Category", 2);
        }

        if (pageType == typeof(NewRequestItemPage))
        {
            return ("New Request — Item", 3);
        }

        if (pageType == typeof(NewRequestDetailsPage))
        {
            return ("New Request — Details", 4);
        }

        if (pageType == typeof(NewRequestSummaryPage))
        {
            return ("New Request — Confirm", 5);
        }

        if (pageType == typeof(NewRequestResultPage))
        {
            return ("New Request — Complete", 6);
        }

        return ("New Request", 0);
    }

    private void UpdateHeaderProgress(string[] labelKeys, string[] fallbacks, int stepIndex)
    {
        HeaderSteps.Clear();
        for (var index = 0; index < labelKeys.Length; index++)
        {
            var localized = labelKeys[index].GetLocalized();
            var label = string.Equals(localized, labelKeys[index], StringComparison.Ordinal)
                ? fallbacks[index]
                : localized;
            var state = index + 1 < stepIndex
                ? HeaderStepState.Complete
                : index + 1 == stepIndex
                    ? HeaderStepState.Current
                    : HeaderStepState.Pending;
            HeaderSteps.Add(new HeaderStep
            {
                Label = label,
                State = state,
                StepNumber = index + 1,
                IsFirst = index == 0,
                IsLast = index == labelKeys.Length - 1,
                PreviousComplete = index > 0 && HeaderSteps[^1].State == HeaderStepState.Complete,
            });
        }

        IsHeaderProgressVisible = stepIndex >= 1 && stepIndex <= labelKeys.Length;
    }

    private void HideHeaderProgress()
    {
        HeaderSteps.Clear();
        IsHeaderProgressVisible = false;
    }

    private void UpdateWaitlistHeader()
    {
        HeaderText = string.IsNullOrWhiteSpace(SelectedBuilding)
            ? "Waitlist"
            : BuildingScope.IsAllBuildings(SelectedBuilding)
                ? "Waitlist for every building"
                : $"Waitlist for \"{SelectedBuilding}\"";
    }

    private void UpdateWaitlistDetailHeader()
    {
        if (NavigationService.Frame?.Content is not WaitlistViewDetailPage detailPage
            || detailPage.ViewModel.Item is not SampleOrder item)
        {
            HeaderText = "Details";
            return;
        }

        var jobType = ResolveRequestItemName(item);
        var workCenter = string.IsNullOrWhiteSpace(item.RequestedPressName)
            ? "Unknown Work Center"
            : item.RequestedPressName;

        HeaderText = $"Details for {jobType}, requested by {workCenter}";
    }

    /// <summary>
    /// The name the detail header gives the request's Item.
    /// </summary>
    /// <remarks>
    /// It is read from the Item catalog by the request's own identity — the Item code — rather than from a
    /// picture file name. The picture used to name the Item because every Item had its own built-in artwork; an
    /// Item's picture is now either one somebody configured or the no-image placeholder, and neither of those
    /// names anything. An Item the catalog does not describe falls back to the card's own Line 1 phrase.
    /// </remarks>
    private static string ResolveRequestItemName(SampleOrder item)
    {
        var definition = RequestItemCatalog.FindById(item.ItemCode);

        return definition is null
            ? item.Title
            : RequestItemCatalog.ResolveDisplayName(definition);
    }

    partial void OnSelectedBuildingChanged(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        _buildingSelectionService.SelectedBuilding = value;
        RefreshBuildingCards();

        if (_isWaitlistPageActive)
        {
            UpdateWaitlistHeader();
        }
    }

    /// <summary>
    /// Follows a choice made anywhere else — the read that arrives after the shell opens, or another screen's
    /// own selection — so the header never states a building the rest of the application is not using.
    /// </summary>
    private void OnBuildingSelectionChanged(object? sender, EventArgs e)
    {
        if (!string.Equals(SelectedBuilding, _buildingSelectionService.SelectedBuilding, StringComparison.Ordinal))
        {
            SelectedBuilding = _buildingSelectionService.SelectedBuilding;
        }

        RefreshBuildingCards();

        if (_isWaitlistPageActive)
        {
            UpdateWaitlistHeader();
        }
    }

    /// <summary>
    /// Follows an edit to the plant's building list, so a building added or renamed on the settings screen is
    /// offered in the header without the session restarting.
    /// </summary>
    private void OnBuildingsChanged(object? sender, EventArgs e) => RefreshBuildingCards();
}
