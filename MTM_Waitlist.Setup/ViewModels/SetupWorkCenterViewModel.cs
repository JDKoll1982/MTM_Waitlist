using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Contracts.ViewModels;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Permissions;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Shared.Dialogs;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Shared.Helpers;
using MTM_Waitlist.Module_Shared.Services;
using MTM_Waitlist.Module_Core.Models;

namespace MTM_Waitlist.Module_Setup.ViewModels;

public partial class SetupWorkCenterViewModel : ObservableRecipient, INavigationAware
{
    private const string DefaultWorkCenterImagePath = ImagePicturePolicy.NoImagePath;

    private readonly INavigationService _navigationService;
    private readonly ISetupWorkflowService _workflowService;
    private readonly ISetupWorkCenterService _workCenterService;
    private readonly IWorkCenterImageService _imageLocationService;
    private readonly IWorkCenterCatalogService _workCenterCatalogService;
    private readonly IBuildingSelectionService _buildingSelectionService;
    private readonly IPermissionService _permissionService;
    private readonly HashSet<string> _hotWorkCenterNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly ObservableCollection<SetupWorkCenter> _displayedHotWorkCenters = new();
    private readonly ObservableCollection<SetupWorkCenter> _displayedOtherWorkCenters = new();

    [ObservableProperty]
    public partial SetupWorkCenter? SelectedWorkCenter
    {
        get; set;
    }

    [ObservableProperty]
    public partial string WorkCenterNameInput
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string BuildingInput
    {
        get; set;
    } = string.Empty;

    /// <summary>
    /// The designation the Add / Edit work center dialog is offering for the work center it is about to save
    /// (016 FR-001).
    /// </summary>
    /// <remarks>
    /// The dialog is the only place the designation is chosen, so this is a value being staged for a save rather than
    /// a live switch: the add and update commands write it once, after the row itself has been saved, so a rename
    /// never carries a designation change as a side effect and vice versa.
    /// </remarks>
    [ObservableProperty]
    public partial bool WorkCenterIsGenericInput
    {
        get; set;
    }

    [ObservableProperty]
    public partial string StatusMessage
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy
    {
        get; set;
    }

    [ObservableProperty]
    public partial string FilterText
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial bool IsOtherWorkCentersExpanded
    {
        get; set;
    }

    [ObservableProperty]
    public partial bool IsLocalWorkCentersVisible
    {
        get; set;
    } = true;

    public SetupWorkflowState State => _workflowService.State;

    public ObservableCollection<SetupWorkCenter> Workstations => State.WorkCenters;

    public ObservableCollection<SetupWorkCenter> DisplayedHotWorkCenters => _displayedHotWorkCenters;

    public ObservableCollection<SetupWorkCenter> DisplayedOtherWorkCenters => _displayedOtherWorkCenters;

    public string OtherWorkCentersHeader => IsOtherWorkCentersExpanded
        ? "Hide Other Work Centers"
        : "Show Other Work Centers";

    partial void OnIsOtherWorkCentersExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(OtherWorkCentersHeader));
    }

    public IReadOnlyList<string> Buildings => _buildingSelectionService.Buildings;

    /// <summary>
    /// Whether the signed-in person may add, rename or remove a work centre, answered from
    /// <c>permission.setup.work_centers</c> rather than from a list of role names kept here (FR-054).
    /// </summary>
    /// <remarks>
    /// False until the page's permission read returns, so the management controls are never offered on a guess.
    /// The retired list carried a <c>Setup Tech</c> entry that matched no role the catalogue holds, so a plain
    /// Setup person was given work-centre setup by default; the owner flips the permission on for whoever needs
    /// it instead (FR-107).
    /// </remarks>
    [ObservableProperty]
    public partial bool CanManageWorkCenters
    {
        get; set;
    }

    public SetupWorkCenterViewModel(
        INavigationService navigationService,
        ISetupWorkflowService workflowService,
        ISetupWorkCenterService workCenterService,
        IWorkCenterImageService imageLocationService,
        IWorkCenterCatalogService workCenterCatalogService,
        IBuildingSelectionService buildingSelectionService,
        IPermissionService permissionService)
    {
        _navigationService = navigationService;
        _workflowService = workflowService;
        _workCenterService = workCenterService;
        _imageLocationService = imageLocationService;
        _workCenterCatalogService = workCenterCatalogService;
        _buildingSelectionService = buildingSelectionService;
        _permissionService = permissionService;
    }

    public void OnNavigatedTo(object parameter)
    {
        _buildingSelectionService.BuildingChanged += OnBuildingChanged;
        StatusMessage = State.StatusMessage;
        FilterText = string.Empty;
        BuildingInput = ResolveBuildingInput();
        var buildingFilter = BuildingScope.AsFilter(_buildingSelectionService.SelectedBuilding);
        SelectedWorkCenter = State.WorkCenters.FirstOrDefault(item =>
            (buildingFilter is null
                || string.Equals(item.Building, buildingFilter, StringComparison.OrdinalIgnoreCase))
            && string.Equals(item.Name, State.SelectedWorkCenter, StringComparison.OrdinalIgnoreCase));
        _ = LoadWorkCentersAsync();
        _ = LoadPermissionsAsync();
    }

    /// <summary>
    /// Asks the permission service for the page's one gate when the page is reached, so the answer is read per
    /// visit rather than decided from stored session state at construction (FR-114).
    /// </summary>
    /// <remarks>
    /// The read is issued here rather than in a layout pass, so the page is never drawn from an answer that has
    /// not arrived and the interface thread is never blocked waiting for one. An unreachable store answers from
    /// the key's shipped fallback rather than refusing (FR-050); the failure is recorded rather than swallowed.
    /// </remarks>
    private async Task LoadPermissionsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            CanManageWorkCenters = await _permissionService
                .HasPermissionAsync(PermissionKeys.SetupWorkCenters, cancellationToken)
                .ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Error(
                "SetupWorkCenters",
                ex,
                "The work-centre setup permission could not be read, so the management controls stay hidden rather than being offered on a guess.");
        }
    }

    public void OnNavigatedFrom()
    {
        _buildingSelectionService.BuildingChanged -= OnBuildingChanged;
    }

    [RelayCommand]
    private async Task ContinueAsync()
    {
        if (SelectedWorkCenter is null)
        {
            StatusMessage = "Choose a workstation to continue.";
            return;
        }

        State.SelectedWorkCenter = SelectedWorkCenter.Name;
        State.StatusMessage = string.Empty;
        State.CurrentStep = SetupWorkflowStep.WorkOrderEntry;
        await Task.CompletedTask;
        _navigationService.NavigateTo(SetupRoutes.WorkOrder, null);
    }

    /// <summary>
    /// Takes the work centre a card click named, and nothing when the click was somewhere else.
    /// </summary>
    /// <param name="item">The item the card list reported as clicked.</param>
    public void SelectFromItem(object? item)
    {
        if (item is SetupWorkCenter workCenter)
        {
            SelectedWorkCenter = workCenter;
        }
    }

    /// <summary>Opens one work centre's history, when the action carried the card it belongs to.</summary>
    /// <param name="tag">The tag the card's button carried.</param>
    public void ViewHistoryFrom(object? tag) => ViewHistory(tag as SetupWorkCenter);

    /// <summary>Continues to the next step, after refusing a generic work centre with the reason it cannot be set up.</summary>
    /// <param name="acknowledge">Tells the reader why, in the application's own message window.</param>
    /// <returns>A task that completes when the step has moved on or the refusal was shown.</returns>
    public async Task ContinueWithGenericCheckAsync(Func<MessageDialogRequest, Task> acknowledge)
    {
        if (SelectedWorkCenter is { } workCenter
            && await RefuseGenericSetupAsync(workCenter, acknowledge).ConfigureAwait(true))
        {
            return;
        }

        if (ContinueCommand.CanExecute(null))
        {
            await ContinueCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// A double-click on a card is the Continue button's own gesture: it selects that work centre and moves on, once
    /// the generic refusal has had its say (FR-002).
    /// </summary>
    /// <param name="isControlGesture">Whether the double-click landed inside a control that owns its own gesture.</param>
    /// <param name="workCenter">The card the double-click landed on.</param>
    /// <param name="acknowledge">Tells the reader why a generic work centre cannot be set up.</param>
    /// <returns>A task that completes when the step has moved on or nothing was to be done.</returns>
    public Task ContinueFromCardAsync(
        bool isControlGesture,
        SetupWorkCenter? workCenter,
        Func<MessageDialogRequest, Task> acknowledge)
    {
        if (isControlGesture || workCenter is null)
        {
            return Task.CompletedTask;
        }

        SelectedWorkCenter = workCenter;
        return ContinueWithGenericCheckAsync(acknowledge);
    }

    /// <summary>
    /// Adds a work centre from the answer to the name question, and reads the list again when it was saved.
    /// </summary>
    /// <param name="ask">Asks for the new work centre's fields, or answers null when the question was dismissed.</param>
    /// <returns>A task that completes when the question has closed.</returns>
    public async Task AddWorkCenterWithPromptAsync(Func<Task<(string Name, string Building, bool IsGeneric)?>> ask)
    {
        if (!CanManageWorkCenters)
        {
            return;
        }

        SelectedWorkCenter = null;
        WorkCenterNameInput = string.Empty;
        BuildingInput = Buildings.FirstOrDefault() ?? string.Empty;
        WorkCenterIsGenericInput = false;

        if (await ask().ConfigureAwait(true) is not { } answer)
        {
            return;
        }

        WorkCenterNameInput = answer.Name;
        BuildingInput = answer.Building;
        WorkCenterIsGenericInput = answer.IsGeneric;

        if (AddWorkCenterCommand.CanExecute(null))
        {
            await AddWorkCenterCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Edits the work centre whose own card asked for it, from the answer to the edit question.
    /// </summary>
    /// <param name="card">The row the card's own action was drawn from.</param>
    /// <param name="ask">Asks for the work centre's fields, or answers null when the question was dismissed.</param>
    /// <returns>A task that completes when the question has closed.</returns>
    public async Task EditWorkCenterWithPromptAsync(
        object? card,
        Func<SetupWorkCenter, Task<(string Name, string Building, bool IsGeneric)?>> ask)
    {
        if (!CanManageWorkCenters || card is not SetupWorkCenter workstation)
        {
            return;
        }

        SelectedWorkCenter = workstation;
        WorkCenterIsGenericInput = workstation.IsGeneric;

        if (await ask(workstation).ConfigureAwait(true) is not { } answer)
        {
            return;
        }

        WorkCenterNameInput = answer.Name;
        BuildingInput = answer.Building;
        WorkCenterIsGenericInput = answer.IsGeneric;

        if (UpdateWorkCenterCommand.CanExecute(null))
        {
            await UpdateWorkCenterCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    /// <summary>Removes the work centre whose own card asked for it.</summary>
    /// <param name="tag">The tag the card's menu item carried.</param>
    /// <returns>A task that completes when the work centre has been removed.</returns>
    public async Task RemoveWorkCenterFromAsync(object? tag)
    {
        if (!CanManageWorkCenters || tag is not SetupWorkCenter workstation)
        {
            return;
        }

        SelectedWorkCenter = workstation;

        if (RemoveWorkCenterCommand.CanExecute(null))
        {
            await RemoveWorkCenterCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Says why a generic work centre cannot be set up, and answers whether it was one.
    /// </summary>
    /// <remarks>
    /// A generic work centre raises requests without a work order, so there is no job to set up there and the next
    /// step would have nothing to read. The refusal is stated rather than shown as a disabled card: the person needs
    /// to know why the work centre they chose will not open.
    /// </remarks>
    private static async Task<bool> RefuseGenericSetupAsync(
        SetupWorkCenter workCenter,
        Func<MessageDialogRequest, Task> acknowledge)
    {
        if (!workCenter.IsGeneric)
        {
            return false;
        }

        await acknowledge(new MessageDialogRequest
        {
            Kind = MessageKind.Acknowledge,
            Title = "Generic work center",
            Message = $"{workCenter.Name} is a generic work center. Requests raised there do not use a work order, "
                + "so there is no setup to perform.",
            CancelLabel = "Close",
        }).ConfigureAwait(true);

        return true;
    }

    [RelayCommand]
    private void ViewHistory(SetupWorkCenter? workCenter)
    {
        if (workCenter is null)
        {
            return;
        }

        _navigationService.NavigateTo(
            SetupRoutes.WorkCenterHistory,
            new SetupWorkCenterHistoryNavigationData(workCenter.Name, workCenter.Building));
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await LoadWorkCentersAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task AddWorkCenterAsync()
    {
        if (!CanManageWorkCenters)
        {
            StatusMessage = "You do not have permission to manage workstations.";
            return;
        }

        var result = await _workCenterService.AddWorkCenterAsync(WorkCenterNameInput, BuildingInput).ConfigureAwait(true);
        StatusMessage = result.Message;
        if (result.Success)
        {
            var createdName = WorkCenterNameInput;
            var createdBuilding = BuildingInput;
            var designateGeneric = WorkCenterIsGenericInput;
            WorkCenterNameInput = string.Empty;
            BuildingInput = ResolveBuildingInput();
            await LoadWorkCentersAsync().ConfigureAwait(true);

            // The row has no identity until the save returns, so the designation is written against the record this
            // reload produced, once, and only when the dialog asked for it.
            if (designateGeneric
                && State.WorkCenters.FirstOrDefault(item =>
                    string.Equals(item.Name, createdName, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(item.Building, createdBuilding, StringComparison.OrdinalIgnoreCase)) is { } created)
            {
                await ApplyGenericDesignationAsync(created, true).ConfigureAwait(true);
            }
        }
    }

    [RelayCommand]
    private async Task UpdateWorkCenterAsync()
    {
        if (!CanManageWorkCenters)
        {
            StatusMessage = "You do not have permission to manage workstations.";
            return;
        }

        if (SelectedWorkCenter is null)
        {
            StatusMessage = "Select a workstation to edit.";
            return;
        }

        var target = SelectedWorkCenter;
        var designateGeneric = WorkCenterIsGenericInput;
        var designationChanged = target.IsGeneric != designateGeneric;

        var result = await _workCenterService.UpdateWorkCenterAsync(target.Id, WorkCenterNameInput, BuildingInput).ConfigureAwait(true);
        StatusMessage = result.Message;
        if (result.Success)
        {
            var id = target.Id;
            WorkCenterNameInput = string.Empty;
            BuildingInput = ResolveBuildingInput();
            await LoadWorkCentersAsync().ConfigureAwait(true);

            if (designationChanged
                && State.WorkCenters.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.Ordinal)) is { } updated)
            {
                await ApplyGenericDesignationAsync(updated, designateGeneric).ConfigureAwait(true);
            }
        }
    }

    [RelayCommand]
    private async Task RemoveWorkCenterAsync()
    {
        if (!CanManageWorkCenters)
        {
            StatusMessage = "You do not have permission to manage workstations.";
            return;
        }

        if (SelectedWorkCenter is null)
        {
            StatusMessage = "Select a workstation to remove.";
            return;
        }

        var result = await _workCenterService.RemoveWorkCenterAsync(SelectedWorkCenter.Id).ConfigureAwait(true);
        StatusMessage = result.Message;
        if (result.Success)
        {
            WorkCenterNameInput = string.Empty;
            await LoadWorkCentersAsync().ConfigureAwait(true);
        }
    }

    partial void OnSelectedWorkCenterChanged(SetupWorkCenter? value)
    {
        foreach (var item in State.WorkCenters)
        {
            item.IsSelected = ReferenceEquals(item, value);
        }

        if (value is null)
        {
            return;
        }

        WorkCenterNameInput = value.Name;
        BuildingInput = string.IsNullOrWhiteSpace(value.Building)
            ? ResolveBuildingInput()
            : value.Building;
    }

    /// <summary>
    /// Writes the designation the Add / Edit dialog staged, through its own procedure.
    /// </summary>
    /// <remarks>
    /// Deliberately not part of the work-center upsert: routing it through that write would have made every
    /// designation change carry the row's name and building, so saving a new designation could rename a work center.
    /// </remarks>
    private async Task ApplyGenericDesignationAsync(SetupWorkCenter workCenter, bool isGeneric)
    {
        var result = await _workCenterService
            .SetWorkCenterGenericAsync(workCenter.Id, isGeneric)
            .ConfigureAwait(true);

        StatusMessage = result.Message;

        if (result.Success)
        {
            workCenter.IsGeneric = isGeneric;
        }
    }

    partial void OnFilterTextChanged(string value)
    {
        ApplyFilter();

        // Searching is how a person looks past this computer's own work centers, so text in the box opens the other
        // work centers and clearing it closes them again, exactly as the New Request step does. A computer with no
        // local work centers keeps them open, because collapsing there would leave the page with no cards at all.
        IsOtherWorkCentersExpanded = !string.IsNullOrWhiteSpace(value) || _hotWorkCenterNames.Count == 0;
    }

    private void OnBuildingChanged(object? sender, EventArgs e)
    {
        BuildingInput = ResolveBuildingInput();
        ApplyFilter();
    }

    /// <summary>
    /// The building a work centre added from this screen is filed under: the one in effect, or nothing while every
    /// building is in effect, because "every building" is not a building a work centre can stand in.
    /// </summary>
    private string ResolveBuildingInput() =>
        BuildingScope.AsFilter(_buildingSelectionService.SelectedBuilding) ?? string.Empty;

    private async Task LoadWorkCentersAsync()
    {
        IsBusy = true;
        try
        {
            var items = await _workCenterService.GetWorkCentersAsync().ConfigureAwait(true);
            State.WorkCenters.Clear();
            foreach (var item in items)
            {
                item.ImagePath = await ResolveWorkCenterImagePathAsync(item).ConfigureAwait(true);
                State.WorkCenters.Add(item);
            }

            await LoadHotWorkCenterNamesAsync().ConfigureAwait(true);
            ApplyFilter();

            var allVisible = _displayedHotWorkCenters.Concat(_displayedOtherWorkCenters).ToArray();
            if (SelectedWorkCenter is null && allVisible.Length > 0)
            {
                SelectedWorkCenter = allVisible.FirstOrDefault(item => string.Equals(item.Name, State.SelectedWorkCenter, StringComparison.OrdinalIgnoreCase))
                    ?? allVisible[0];
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadHotWorkCenterNamesAsync(CancellationToken cancellationToken = default)
    {
        _hotWorkCenterNames.Clear();
        try
        {
            var catalog = await _workCenterCatalogService
                .GetCatalogAsync(_workCenterCatalogService.GetCurrentComputerName(), cancellationToken)
                .ConfigureAwait(true);
            foreach (var name in catalog.HotWorkCenters)
            {
                _hotWorkCenterNames.Add(name.Trim());
            }

            AppLog.Info("SetupWorkstation", $"Local work centers loaded for the setup selection screen. Count={_hotWorkCenterNames.Count}.");
        }
        catch (Exception ex)
        {
            AppLog.Error("SetupWorkstation", ex, "Failed to load Local work centers for the setup selection screen.");
        }

        UpdateWorkCenterSectionsVisibility();
    }

    private void UpdateWorkCenterSectionsVisibility()
    {
        var hasLocalWorkCenters = _hotWorkCenterNames.Count > 0;
        IsLocalWorkCentersVisible = hasLocalWorkCenters;
        // When this computer has no configured local work centers, show the others by default.
        IsOtherWorkCentersExpanded = !hasLocalWorkCenters;
    }

    private async Task<string> ResolveWorkCenterImagePathAsync(SetupWorkCenter workstation, CancellationToken cancellationToken = default)
    {
        if (_imageLocationService is null || string.IsNullOrWhiteSpace(workstation.Id))
        {
            return DefaultWorkCenterImagePath;
        }

        // Initialized on demand rather than assumed. Nothing initializes this service at startup, so a guard that
        // bailed out while it was not ready yet left every card on the placeholder for the whole first visit, and
        // the pictures configured for the work centers only appeared once some other screen had got there first.
        if (!await _imageLocationService.EnsureInitializedAsync(cancellationToken).ConfigureAwait(true))
        {
            return DefaultWorkCenterImagePath;
        }

        try
        {
            var resolvedPath = await _imageLocationService
                .ResolveWorkCenterImagePathAsync(workstation.Id, cancellationToken)
                .ConfigureAwait(true);
            return string.IsNullOrWhiteSpace(resolvedPath)
                ? DefaultWorkCenterImagePath
                : resolvedPath;
        }
        catch (Exception)
        {
            // A broken image override or catalog query should never blank the card.
            return DefaultWorkCenterImagePath;
        }
    }

    private void ApplyFilter()
    {
        _displayedHotWorkCenters.Clear();
        _displayedOtherWorkCenters.Clear();

        var normalizedFilter = FilterText.Trim();
        var selectedBuilding = BuildingScope.AsFilter(_buildingSelectionService.SelectedBuilding);
        var filteredItems = State.WorkCenters.Where(item =>
            (selectedBuilding is null
                || string.Equals(item.Building, selectedBuilding, StringComparison.OrdinalIgnoreCase))
            && (string.IsNullOrWhiteSpace(normalizedFilter)
                || item.Name.Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase)
                || item.CurrentWorkOrder.Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase)
                || item.CurrentSequenceNumber.Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase)
                || item.CurrentPartNumber.Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase)));

        foreach (var workstation in filteredItems)
        {
            if (_hotWorkCenterNames.Contains(workstation.Name))
            {
                _displayedHotWorkCenters.Add(workstation);
            }
            else
            {
                _displayedOtherWorkCenters.Add(workstation);
            }
        }

        if (SelectedWorkCenter is not null
            && !_displayedHotWorkCenters.Contains(SelectedWorkCenter)
            && !_displayedOtherWorkCenters.Contains(SelectedWorkCenter))
        {
            SelectedWorkCenter = _displayedHotWorkCenters.FirstOrDefault()
                ?? _displayedOtherWorkCenters.FirstOrDefault();
        }
    }
}
