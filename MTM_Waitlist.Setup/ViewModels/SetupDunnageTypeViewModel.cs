using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.UI.Xaml;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Contracts.ViewModels;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Module_Setup.ViewModels;

/// <summary>
/// What a status line is saying, so the screen can colour it: a confirmation of something done, a notice that
/// something was looked for and not found, a refusal or fault, or a plain note.
/// </summary>
public enum SetupStatusKind
{
    /// <summary>A plain note or an empty state: the normal secondary text colour.</summary>
    Neutral,

    /// <summary>A confirmation that something was done: green.</summary>
    Success,

    /// <summary>Something was looked for and not found: amber.</summary>
    Warning,

    /// <summary>A refusal or a fault: red.</summary>
    Error,
}

public partial class SetupDunnageTypeViewModel : ObservableRecipient, INavigationAware
{
    /// <summary>
    /// Placeholder scrap value used by the workflow to indicate "no scrap choice has
    /// been made yet". It is excluded from the picker so the Continue gate can
    /// require an explicit decision. The value and the rule live in
    /// <see cref="ScrapDecisionRules"/> so Setup and New Request cannot diverge (FR-031).
    /// </summary>
    private static string RequiredScrapPlaceholder => ScrapDecisionRules.RequiredPlaceholder;

    private readonly INavigationService _navigationService;
    private readonly ISetupWorkflowService _workflowService;
    private readonly ISetupDialogService _dialogService;
    private readonly ObservableCollection<string> _displayScrapTypes = [];

    /// <summary>
    /// Brings the picker's collection in line with <see cref="SetupWorkflowState.ScrapTypes"/> without replacing
    /// the collection instance, so the picker keeps its selection while the items change under it.
    /// </summary>
    private void SyncDisplayScrapTypes()
    {
        var displayed = new List<string>();
        foreach (var scrapType in State.ScrapTypes)
        {
            if (!string.Equals(scrapType, RequiredScrapPlaceholder, StringComparison.OrdinalIgnoreCase))
            {
                displayed.Add(scrapType);
            }
        }

        for (var index = 0; index < displayed.Count; index++)
        {
            if (index < _displayScrapTypes.Count)
            {
                if (!string.Equals(_displayScrapTypes[index], displayed[index], StringComparison.Ordinal))
                {
                    _displayScrapTypes[index] = displayed[index];
                }
            }
            else
            {
                _displayScrapTypes.Add(displayed[index]);
            }
        }

        while (_displayScrapTypes.Count > displayed.Count)
        {
            _displayScrapTypes.RemoveAt(_displayScrapTypes.Count - 1);
        }
    }

    private static string LocalizeOrDefault(string key, string fallback)
    {
        var localized = key.GetLocalized();
        return string.Equals(localized, key, StringComparison.Ordinal) ? fallback : localized;
    }

    [ObservableProperty]
    public partial string StatusMessage
    {
        get; set;
    } = string.Empty;

    /// <summary>What the status line is saying, which is what decides its colour.</summary>
    [ObservableProperty]
    public partial SetupStatusKind StatusMessageKind
    {
        get; set;
    } = SetupStatusKind.Neutral;

    public bool IsStatusMessageSuccess => StatusMessageKind == SetupStatusKind.Success;

    public bool IsStatusMessageWarning => StatusMessageKind == SetupStatusKind.Warning;

    public bool IsStatusMessageError => StatusMessageKind == SetupStatusKind.Error;

    public bool IsStatusMessageNeutral => StatusMessageKind == SetupStatusKind.Neutral;

    partial void OnStatusMessageKindChanged(SetupStatusKind value)
    {
        OnPropertyChanged(nameof(IsStatusMessageSuccess));
        OnPropertyChanged(nameof(IsStatusMessageWarning));
        OnPropertyChanged(nameof(IsStatusMessageError));
        OnPropertyChanged(nameof(IsStatusMessageNeutral));
    }

    /// <summary>Records the status line's text and what kind of status it is, so the screen colours it to match.</summary>
    private void SetStatusMessage(string message, SetupStatusKind kind)
    {
        StatusMessage = message;
        StatusMessageKind = kind;
    }

    /// <summary>Records a service outcome: a success is a confirmation, anything else is a refusal or fault.</summary>
    private void SetStatusMessage(SetupSelectionResult result) =>
        SetStatusMessage(result.Message, result.Success ? SetupStatusKind.Success : SetupStatusKind.Error);

    public SetupWorkflowState State => _workflowService.State;

    public IReadOnlyList<SetupDunnageType> DunnageTypes => State.DunnageTypes;

    public IReadOnlyList<SetupDunnagePart> PairAssignments => State.SelectedDunnageParts;

    public IReadOnlyList<string> ScrapTypes => State.ScrapTypes;

    /// <summary>
    /// Scrap options shown in the picker: the workflow's scrap types (which include
    /// the "No Scrap" option), excluding the "Scrap Type Required" placeholder so the
    /// Continue gate still requires an explicit scrap decision.
    /// </summary>
    /// <remarks>
    /// This is one stable collection that is updated in place. Returning a fresh list on every read made the
    /// picker rebuild its items whenever the property was announced, which cleared the ComboBox selection and
    /// wrote that null back into <see cref="SelectedScrapType"/> — undoing the scrap type a command had just set.
    /// </remarks>
    public IReadOnlyList<string> DisplayScrapTypes => _displayScrapTypes;

    /// <summary>
    /// Whether the user has made an explicit scrap decision (picked a real scrap
    /// type or explicitly chose "No Scrap"). Delegates to the shared rule (FR-031).
    /// </summary>
    public bool HasScrapDecision => ScrapDecisionRules.HasScrapDecision(SelectedScrapType);

    /// <summary>Whether the user still needs to make a scrap decision.</summary>
    public bool IsScrapSelectionMissing => !HasScrapDecision;

    /// <summary>Visibility of the inline scrap notification next to the picker.</summary>
    public Visibility ScrapSelectionNotificationVisibility => IsScrapSelectionMissing ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether Continue can be used (a scrap decision has been made).</summary>
    public bool CanContinue => HasScrapDecision;

    /// <summary>Inline notification shown next to the scrap picker when no decision has been made.</summary>
    public string ScrapSelectionMessage => LocalizeOrDefault(
        "Setup_DunnagePair_ScrapSelection.Message",
        "Choose a scrap type or select \"No Scrap\" to continue.");

    public string SelectedScrapType
    {
        get => State.SelectedScrapType;
        set
        {
            if (State.SelectedScrapType == value)
            {
                AppLog.Info("SetupDunnageTypeVm", $"SelectedScrapType setter skipped because value is unchanged. Value='{value}'.");
                return;
            }

            var previous = State.SelectedScrapType;
            State.SelectedScrapType = value;
            State.HasUnsavedChanges = true;
            AppLog.Info("SetupDunnageTypeVm", $"SelectedScrapType changed. Previous='{previous}', New='{State.SelectedScrapType}', HasUnsavedChanges={State.HasUnsavedChanges}.");
            OnPropertyChanged(nameof(SelectedScrapType));
            OnPropertyChanged(nameof(HasScrapDecision));
            OnPropertyChanged(nameof(IsScrapSelectionMissing));
            OnPropertyChanged(nameof(ScrapSelectionNotificationVisibility));
            OnPropertyChanged(nameof(CanContinue));
        }
    }

    public string PageTitle => "Setup_DunnageType.Title".GetLocalized();

    public string ProgressText => "Setup_Progress.Step4".GetLocalized();

    public string CurrentSelectionSummary => State.SelectedDunnageParts.Count == 0
        ? LocalizeOrDefault("Setup_Dunnage_Selection.None", "No dunnage selected")
        : State.SelectedDunnageSummary;

    public SetupDunnageTypeViewModel(
        INavigationService navigationService,
        ISetupWorkflowService workflowService,
        IDunnageWorkflowService dunnageWorkflowService,
        ISetupDialogService dialogService)
    {
        _navigationService = navigationService;
        _workflowService = workflowService;
        _dialogService = dialogService;
    }

    public void OnNavigatedTo(object parameter)
    {
        try
        {
            AppLog.Info("SetupDunnageTypeVm", "OnNavigatedTo started.");
            var requiredPlaceholder = State.ScrapTypes.FirstOrDefault() ?? string.Empty;
            var currentSetting = string.IsNullOrWhiteSpace(State.SelectedScrapType)
                ? requiredPlaceholder
                : State.SelectedScrapType;
            AppLog.Info("SetupDunnageTypeVm", $"OnNavigatedTo scrap bootstrap. Placeholder='{requiredPlaceholder}', CurrentSetting='{currentSetting}', ScrapTypeCount={State.ScrapTypes.Count}, ScrapTypes='{string.Join(" | ", State.ScrapTypes)}'.");

            // The picker items are refreshed before the selection is applied, so the selection lands on an
            // existing item rather than being cleared by an item-list change.
            SyncDisplayScrapTypes();

            // Preserve whatever the workflow already selected (a saved value or an
            // explicit choice). The "Scrap Type Required" placeholder is excluded
            // from the picker and is represented as an empty selection so the
            // Continue gate requires an explicit scrap decision.
            State.SelectedScrapType = string.Equals(currentSetting, RequiredScrapPlaceholder, StringComparison.OrdinalIgnoreCase)
                ? string.Empty
                : currentSetting;
            AppLog.Info("SetupDunnageTypeVm", $"OnNavigatedTo final scrap selection applied. SelectedScrapType='{State.SelectedScrapType}'.");

            StatusMessage = State.StatusMessage;
            StatusMessageKind = SetupStatusKind.Neutral;

            if (State.DunnageTypes.Count == 0 && string.IsNullOrWhiteSpace(StatusMessage))
            {
                SetStatusMessage(
                    "No receiving dunnage definitions are available for this part and sequence.",
                    SetupStatusKind.Warning);
            }

            OnPropertyChanged(nameof(PageTitle));
            OnPropertyChanged(nameof(ProgressText));
            OnPropertyChanged(nameof(CurrentSelectionSummary));
            OnPropertyChanged(nameof(DunnageTypes));
            OnPropertyChanged(nameof(PairAssignments));
            OnPropertyChanged(nameof(ScrapTypes));
            OnPropertyChanged(nameof(HasScrapDecision));
            OnPropertyChanged(nameof(IsScrapSelectionMissing));
            OnPropertyChanged(nameof(ScrapSelectionNotificationVisibility));
            OnPropertyChanged(nameof(CanContinue));
            OnPropertyChanged(nameof(SelectedScrapType));
            AppLog.Info("SetupDunnageTypeVm", $"OnNavigatedTo completed. AvailableTypeCount={State.DunnageTypes.Count}, PairAssignments={State.SelectedDunnageParts.Count}.");
        }
        catch (Exception ex)
        {
            AppLog.Error("SetupDunnageTypeVm", ex, "OnNavigatedTo failed.");
            throw;
        }
    }

    public void OnNavigatedFrom()
    {
    }

    [RelayCommand]
    private void Back()
    {
        _navigationService.GoBack();
    }

    [RelayCommand]
    private async Task AddDunnageAsync()
    {
        var selectedPart = await ShowImageSearchDialogAsync().ConfigureAwait(true);
        if (selectedPart is null)
        {
            return;
        }

        var result = await _workflowService.AddDunnagePartToPairAsync(selectedPart).ConfigureAwait(true);
        SetStatusMessage(result);
        OnPropertyChanged(nameof(CurrentSelectionSummary));
        OnPropertyChanged(nameof(PairAssignments));
        OnPropertyChanged(nameof(State));
    }

    /// <summary>
    /// Shows the image-backed Dunnage part search dialog and returns the part the
    /// user picked (or <c>null</c> when dismissed). Overridable in tests.
    /// </summary>
    protected virtual Task<SetupDunnagePart?> ShowImageSearchDialogAsync()
    {
        return _dialogService.ShowDunnageImageSearchDialogAsync();
    }

    /// <summary>
    /// Scans the selected operation note and the work-order-level note for dunnage, lets the reader validate the
    /// candidate lines, and adds the selected dunnage parts to the current pair.
    /// </summary>
    [RelayCommand]
    private async Task CheckWorkOrderNotesAsync()
    {
        var selectedParts = await ShowWorkOrderNotesDialogAsync(
            State.NormalizedWorkOrder,
            State.SelectedSequence).ConfigureAwait(true);

        if (selectedParts is null || selectedParts.Count == 0)
        {
            return;
        }

        var addedCount = 0;
        foreach (var part in selectedParts)
        {
            var result = await _workflowService.AddDunnagePartToPairAsync(part).ConfigureAwait(true);
            if (result.Success)
            {
                addedCount++;
            }

            SetStatusMessage(result);
        }

        if (selectedParts.Count > 1)
        {
            SetStatusMessage(
                $"{addedCount} dunnage part(s) added from the work order notes.",
                addedCount > 0 ? SetupStatusKind.Success : SetupStatusKind.Error);
        }

        OnPropertyChanged(nameof(CurrentSelectionSummary));
        OnPropertyChanged(nameof(PairAssignments));
        OnPropertyChanged(nameof(State));
    }

    /// <summary>Shows the notes scan window and returns the parts the reader validated, or null when dismissed.</summary>
    protected virtual Task<IReadOnlyList<SetupDunnagePart>?> ShowWorkOrderNotesDialogAsync(
        string normalizedWorkOrder,
        string sequenceNumber)
    {
        return _dialogService.ShowWorkOrderNotesDialogAsync(normalizedWorkOrder, sequenceNumber);
    }

    /// <summary>
    /// Reads every operation's subordinate parts for the whole work order, names the scrap type each one states, and
    /// when the reader picks one in the results window sets the Scrap Type picker to it.
    /// </summary>
    [RelayCommand]
    private async Task CheckWorkOrderScrapAsync()
    {
        var result = await _workflowService.CheckWorkOrderScrapAsync().ConfigureAwait(true);
        if (!result.HasMatches)
        {
            SetStatusMessage(
                result.Message,
                result.Status == SetupScrapCheckStatus.Failed ? SetupStatusKind.Error : SetupStatusKind.Warning);
            return;
        }

        var scrapType = await ShowScrapCheckDialogAsync(result.Matches).ConfigureAwait(true);
        if (string.IsNullOrWhiteSpace(scrapType))
        {
            return;
        }

        SyncDisplayScrapTypes();
        SelectedScrapType = scrapType;
        State.RecordWorkOrderScrapChoice(result.Matches, scrapType);
        SetStatusMessage($"Scrap type set to {scrapType} from the work order.", SetupStatusKind.Success);
    }

    /// <summary>Shows the scrap names the subordinate parts state and returns the scrap type chosen, or null.</summary>
    protected virtual Task<string?> ShowScrapCheckDialogAsync(IReadOnlyList<SetupScrapNameMatch> matches)
    {
        return _dialogService.ShowScrapCheckDialogAsync(State.NormalizedWorkOrder, State.SelectedSequence, matches);
    }

    [RelayCommand]
    private async Task RemoveAssignedAsync(SetupDunnagePart? assignedPart)
    {
        if (assignedPart is null)
        {
            return;
        }

        var result = await _workflowService.RemoveDunnagePartAsync(assignedPart.Id).ConfigureAwait(true);
        SetStatusMessage(result);
        OnPropertyChanged(nameof(CurrentSelectionSummary));
        OnPropertyChanged(nameof(PairAssignments));
    }

    [RelayCommand]
    private async Task ClearAllForPairAsync()
    {
        var result = await _workflowService.ClearAllDunnageForPairAsync().ConfigureAwait(true);
        SetStatusMessage(result);
        OnPropertyChanged(nameof(CurrentSelectionSummary));
        OnPropertyChanged(nameof(PairAssignments));
    }

    /// <summary>
    /// Clears the pair's whole dunnage list once the reader has confirmed that is what they meant.
    /// </summary>
    /// <remarks>
    /// Asking is handed in because a question needs a window, which a view model must not open for itself.
    /// </remarks>
    /// <param name="ask">Asks the reader one question and reports whether they took the act.</param>
    /// <returns>A task that completes when the list has been cleared or the question was declined.</returns>
    public async Task ClearAllForPairWithConfirmationAsync(Func<MessageDialogRequest, Task<bool>> ask)
    {
        var confirmed = await ask(new MessageDialogRequest
        {
            Kind = MessageKind.DestructiveConfirm,
            Title = LocalizeOrDefault("Setup_DunnagePair_ClearAll.DialogTitle", "Clear all dunnage assignments?"),
            Message = LocalizeOrDefault("Setup_DunnagePair_ClearAll.DialogMessage", "This will remove all dunnage assignments for the current part/sequence pair."),
            ActLabel = LocalizeOrDefault("Setup_DunnagePair_ClearAll.Confirm", "Clear All"),
            CancelLabel = LocalizeOrDefault("Setup_DunnagePair_ClearAll.Cancel", "Cancel"),
        }).ConfigureAwait(true);

        if (confirmed && ClearAllForPairCommand.CanExecute(null))
        {
            await ClearAllForPairCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Adds the scrap type the reader typed, and does nothing when they closed the question unanswered.
    /// </summary>
    /// <param name="scrapType">What the question collected, or null when it was dismissed.</param>
    public void AddScrapTypeFromText(string? scrapType)
    {
        if (scrapType is null)
        {
            AppLog.Info("SetupDunnageTypeVm", "The add-scrap question was dismissed without a value, so nothing was added.");
            return;
        }

        AddScrapType(scrapType);
    }

    [RelayCommand]
    private async Task ContinueToReviewAsync()
    {
        if (State.SelectedDunnageParts.Count > 0 || await ConfirmNoDunnageAsync().ConfigureAwait(true))
        {
            _navigationService.NavigateTo(SetupRoutes.Review, null);
        }
    }

    protected virtual Task<bool> ConfirmNoDunnageAsync()
    {
        return _dialogService.ConfirmNoDunnageAsync();
    }

    public void AddScrapType(string? scrapType)
    {
        AppLog.Info("SetupDunnageTypeVm", $"AddScrapType invoked. RawInput='{scrapType}'.");
        var normalized = scrapType?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            AppLog.Info("SetupDunnageTypeVm", "AddScrapType ignored because input was empty after normalization.");
            return;
        }

        var existed = State.ScrapTypes.Any(existing => string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase));
        if (!State.ScrapTypes.Any(existing => string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase)))
        {
            State.ScrapTypes.Add(normalized);
            AppLog.Info("SetupDunnageTypeVm", $"AddScrapType appended new scrap type. Value='{normalized}'.");
        }
        else
        {
            AppLog.Info("SetupDunnageTypeVm", $"AddScrapType found existing value and did not append. Value='{normalized}'.");
        }

        SyncDisplayScrapTypes();
        SelectedScrapType = normalized;
        State.HasUnsavedChanges = true;
        AppLog.Info("SetupDunnageTypeVm", $"AddScrapType completed. AddedNewValue={!existed}, FinalSelectedScrapType='{SelectedScrapType}', ScrapTypeCount={State.ScrapTypes.Count}, ScrapTypes='{string.Join(" | ", State.ScrapTypes)}'.");
        OnPropertyChanged(nameof(ScrapTypes));
    }
}