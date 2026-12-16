using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Contracts.ViewModels;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Module_Shared.Helpers;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.Services;

namespace MTM_Waitlist.Module_Waitlist.ViewModels;

/// <summary>
/// Final confirmation step of the New Request wizard. It shows the request summary and the coil on the job
/// current at confirmation time, and submits the request when the user confirms. It presents no queue or
/// wait figure: no source produces one, so there is nothing to show until a specification defines it.
/// </summary>
public partial class NewRequestSummaryViewModel : ObservableRecipient, INavigationAware
{
    private readonly INavigationService _navigationService;
    private readonly IWaitlistRequestService _requestService;
    private readonly ICoilAvailabilityService _coilAvailabilityService;

    /// <summary>
    /// The reader that answers what job the work center is running now, so the submit guard compares two real
    /// values instead of the work center's name with itself (026 MOD-001, FR-001). Null on a host that has no
    /// store to ask, which leaves the guard unable to prove a change and therefore never refusing on one.
    /// </summary>
    private readonly IRequestJobPartAvailabilityProvider? _jobAvailabilityProvider;

    /// <summary>
    /// The reader this step resolves the part being asked for through, so the confirmation names and pictures the
    /// same part the waitlist card will (FR-003, FR-018). Null on a headless host, which leaves the step on the one
    /// shared placeholder.
    /// </summary>
    private readonly IPartPictureResolver? _partPictureResolver;
    private readonly IAigaLabelService? _labelService;

    private NewRequestFlowState? _state;
    private AigaLabelResolution? _labelResolution;

    [ObservableProperty]
    public partial bool IsLabelCardVisible { get; set; }

    [ObservableProperty]
    public partial bool CanPrintLabel { get; set; }

    [ObservableProperty]
    public partial string LabelTitleText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LabelStatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LabelWorkOrderText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LabelOperationText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LabelNextOperationText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LabelNextResourceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowLabelStatusInfo { get; set; }

    [ObservableProperty]
    public partial bool ShowLabelStatusError { get; set; }

    public bool HasLabelNextOperation => !string.IsNullOrWhiteSpace(LabelNextOperationText);

    public bool HasLabelNextResource => !string.IsNullOrWhiteSpace(LabelNextResourceText);

    partial void OnLabelNextOperationTextChanged(string value) => OnPropertyChanged(nameof(HasLabelNextOperation));

    partial void OnLabelNextResourceTextChanged(string value) => OnPropertyChanged(nameof(HasLabelNextResource));

    /// <summary>
    /// The part this confirmation is asking for, or empty when the request names no particular material. Read from
    /// the same rule the card's own identifier uses, so the step cannot promise a different part from the one the
    /// request will name (FR-018).
    /// </summary>
    [ObservableProperty]
    public partial string PartNumber
    {
        get; set;
    } = string.Empty;

    /// <summary>Whether this step names a part at all — a request about no material draws no part block.</summary>
    public bool HasPart => !string.IsNullOrWhiteSpace(PartNumber);

    partial void OnPartNumberChanged(string value) => OnPropertyChanged(nameof(HasPart));

    /// <summary>
    /// The part's picture, and the one shared placeholder when the part cannot be pictured. Never empty: a part
    /// with no picture is shown with the placeholder rather than a blank space (FR-014, FR-018).
    /// </summary>
    [ObservableProperty]
    public partial string PartPicturePath
    {
        get; set;
    } = ImagePicturePolicy.NoImagePath;

    [ObservableProperty]
    public partial string WorkCenter
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string CategoryText
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string ItemText
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial bool HasItem
    {
        get; set;
    }

    /// <summary>
    /// One row per entry this confirmation will raise — every die the operator chose, in the order they will be
    /// raised — rather than the request's single value, which showed one die while several were raised (FR-054).
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> DetailLines
    {
        get; set;
    } = Array.Empty<string>();

    [ObservableProperty]
    public partial bool HasDetail
    {
        get; set;
    }

    [ObservableProperty]
    public partial bool IsCoilVisible
    {
        get; set;
    }

    [ObservableProperty]
    public partial string CoilNumber
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string CoilQuantityOnHand
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string CoilDescription
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string CoilAverageWeight
    {
        get; set;
    } = string.Empty;

    /// <summary>
    /// Whether an average coil weight was actually resolved for the coil on the job. The row is hidden when
    /// it was not, so the confirm step never shows a labelled value nobody produced (FR-012/FR-013).
    /// </summary>
    public bool HasCoilAverageWeight => !string.IsNullOrWhiteSpace(CoilAverageWeight);

    partial void OnCoilAverageWeightChanged(string value) => OnPropertyChanged(nameof(HasCoilAverageWeight));

    [ObservableProperty]
    public partial bool IsSubmitting
    {
        get; set;
    }

    [ObservableProperty]
    public partial bool IsStatusVisible
    {
        get; set;
    }

    [ObservableProperty]
    public partial bool IsStatusError
    {
        get; set;
    }

    [ObservableProperty]
    public partial string StatusMessage
    {
        get; set;
    } = string.Empty;

    /// <summary>
    /// Whether this confirmation raises <b>more than one</b> request. A job carrying several dies is one request
    /// per die the operator chose, so the step says so rather than submitting several entries silently (FR-054).
    /// </summary>
    [ObservableProperty]
    public partial bool HasMultipleRequests
    {
        get; set;
    }

    /// <summary>
    /// How many requests this confirmation raises, or raised — resolved through the resource mechanism, so it is
    /// plain language and never a bare resource key (FR-022). Empty for the ordinary single request.
    /// </summary>
    [ObservableProperty]
    public partial string RequestCountText
    {
        get; set;
    } = string.Empty;

    public bool CanSubmit => !IsSubmitting;

    partial void OnIsSubmittingChanged(bool value) => OnPropertyChanged(nameof(CanSubmit));

    public NewRequestSummaryViewModel(
        INavigationService navigationService,
        IWaitlistRequestService requestService,
        ICoilAvailabilityService coilAvailabilityService,
        IPartPictureResolver? partPictureResolver = null,
        IRequestJobPartAvailabilityProvider? jobAvailabilityProvider = null,
        IAigaLabelService? labelService = null)
    {
        _navigationService = navigationService;
        _requestService = requestService;
        _coilAvailabilityService = coilAvailabilityService;
        _partPictureResolver = partPictureResolver;
        _jobAvailabilityProvider = jobAvailabilityProvider;
        _labelService = labelService;
    }

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is not NewRequestFlowState state || state.Item is null)
        {
            _navigationService.GoBack();
            return;
        }

        _state = state;
        WorkCenter = state.WorkCenter;
        CategoryText = NewRequestItemViewModel.ResolveCategoryName(state.Category ?? state.Item.Category);
        ItemText = NewRequestItemViewModel.ResolveItemName(state.Item);
        HasItem = !string.IsNullOrWhiteSpace(ItemText);
        DetailLines = state.DetailLines();
        HasDetail = DetailLines.Count > 0;
        IsSubmitting = false;
        IsStatusVisible = false;
        IsStatusError = false;
        StatusMessage = string.Empty;

        // The same rule the waitlist card reads, asked with the request the step is about to raise: a component
        // Item's part is the answer the operator gave, which only a request carries (FR-019, FR-035).
        PartNumber = WaitlistRequestTitles.ResolveMaterialPartNumber(
            new WaitlistRequest { Item = state.Item.Id, InputValue = state.InputValue },
            state.Availability) ?? string.Empty;
        PartPicturePath = ImagePicturePolicy.NoImagePath;
        if (HasPart)
        {
            _ = LoadPartPictureAsync(PartNumber);
        }

        AnnounceHowManyRequests(state);

        ResetCoilDetail();
        if (IsCoilRequest(state))
        {
            _ = LoadCoilAsync();
        }

        ResetLabel();
        if (IsFinishedProductPickup(state) && HasPart)
        {
            IsLabelCardVisible = true;
            LabelStatusText = AigaLabelPresentation.CheckingMessage;
            ShowLabelStatusInfo = true;
            ShowLabelStatusError = false;
            _ = ResolveLabelAsync(state, PartNumber);
        }
    }

    /// <summary>
    /// Whether the request is a pickup of the work center's finished product — the product pickups the Item step
    /// draws as one Finished Product choice (finished goods, WIP, outside service and non-conforming stock). Only
    /// those carry a production label: a coil, flatstock, component, die or dunnage pickup moves material and has no
    /// label to print.
    /// </summary>
    private static bool IsFinishedProductPickup(NewRequestFlowState state) =>
        string.Equals((state.Category ?? state.Item!.Category).ToString(), RequestCategory.Pickup.ToString(), StringComparison.OrdinalIgnoreCase)
        && state.Item is not null
        && RequestItemCatalog.IsFinishedProductPickup(state.Item.Id);

    [RelayCommand]
    private async Task PrintLabelAsync()
    {
        if (_labelService is null || _labelResolution is not { IsAvailable: true } resolution)
        {
            return;
        }

        try
        {
            await _labelService.ShowPrintPromptAsync(resolution);
        }
        catch (Exception exception)
        {
            AppLog.Error("NewRequestSummary", exception, "The AIGA label prompt failed.");
        }
    }

    private void ResetLabel()
    {
        _labelResolution = null;
        IsLabelCardVisible = false;
        CanPrintLabel = false;
        LabelTitleText = string.Empty;
        LabelStatusText = string.Empty;
        LabelWorkOrderText = string.Empty;
        LabelOperationText = string.Empty;
        LabelNextOperationText = string.Empty;
        LabelNextResourceText = string.Empty;
        ShowLabelStatusInfo = false;
        ShowLabelStatusError = false;
    }

    private async Task ResolveLabelAsync(NewRequestFlowState state, string partNumber)
    {
        if (_labelService is null)
        {
            ApplyLabel(new AigaLabelResolution
            {
                IsAvailable = false,
                UnavailableReason = AigaLabelUnavailableReason.ReadFailed,
                PartNumber = partNumber,
            });
            return;
        }

        var description = string.Equals(state.Availability.CoilPartNumber, partNumber, StringComparison.OrdinalIgnoreCase)
            ? state.Availability.CoilDescription
            : string.Empty;
        var context = new AigaLabelContext(
            partNumber,
            description,
            state.Availability.WorkOrder,
            state.Availability.SequenceNumber,
            state.RequesterEmployeeNumber);

        try
        {
            var resolution = await _labelService.ResolveAsync(context).ConfigureAwait(true);
            ApplyLabel(resolution);
        }
        catch (Exception exception)
        {
            AppLog.Error("NewRequestSummary", exception, "Resolving the AIGA label card failed.");
            ApplyLabel(new AigaLabelResolution
            {
                IsAvailable = false,
                UnavailableReason = AigaLabelUnavailableReason.ReadFailed,
                PartNumber = partNumber,
            });
        }
    }

    private void ApplyLabel(AigaLabelResolution resolution)
    {
        _labelResolution = resolution;
        CanPrintLabel = resolution.IsAvailable;
        LabelTitleText = resolution.IsAvailable ? resolution.LabelTitle : string.Empty;
        LabelWorkOrderText = resolution.IsAvailable ? resolution.WorkOrderDisplay : string.Empty;
        LabelOperationText = resolution.IsAvailable ? resolution.Sequence : string.Empty;
        LabelNextOperationText = resolution.IsAvailable ? resolution.NextOperation : string.Empty;
        LabelNextResourceText = resolution.IsAvailable ? resolution.NextResourceId : string.Empty;
        LabelStatusText = resolution.IsAvailable
            ? AigaLabelPresentation.ReadyMessage(resolution)
            : AigaLabelPresentation.UnavailableMessage(resolution.UnavailableReason);
        ShowLabelStatusInfo = false;
        ShowLabelStatusError = !resolution.IsAvailable;
    }

    /// <summary>
    /// Resolves the part's picture off the render path and carries it on the step, so the block draws a value it
    /// was handed (FR-018). A part that cannot be pictured keeps the one shared placeholder (FR-014).
    /// </summary>
    private async Task LoadPartPictureAsync(string partNumber)
    {
        if (_partPictureResolver is null)
        {
            return;
        }

        try
        {
            var resolved = await _partPictureResolver
                .ResolvePartPicturePathAsync(PartPictureLayout.VisualPartScope, partNumber)
                .ConfigureAwait(true);

            if (!string.IsNullOrWhiteSpace(resolved))
            {
                PartPicturePath = resolved;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error(
                "NewRequestSummary",
                ex,
                $"Resolving the picture for part '{partNumber}' failed; the step will draw the no-image placeholder.");
        }
    }

    /// <summary>
    /// Whether this request involves the job's coil, and therefore whether its coil card belongs on this page.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The gate is the <b>Item the requester chose</b>, never the job on its own. A job carrying a coil is ordinary,
    /// and gating on the job made every request raised against it grow a coil card — the card started hidden and the
    /// asynchronous coil read then turned it on a couple of seconds after the page appeared, so a die, dunnage or
    /// scrap request ended up showing detail for a coil that request had nothing to do with.
    /// </para>
    /// <para>
    /// <see cref="RequestItemPickerRules.RequiredJobPart"/> is the same rule the picker uses to decide whether to
    /// offer the Item at all, so the card and the picker cannot disagree about what a request is for — and nothing
    /// here keys on the Item's identity (FR-013).
    /// </para>
    /// </remarks>
    private static bool IsCoilRequest(NewRequestFlowState state)
    {
        if (!state.Availability.HasCoil || state.Item is null)
        {
            return false;
        }

        return RequestItemPickerRules.RequiredJobPart(state.Item) is
            RequestJobPartKind.Coil or RequestJobPartKind.CoilOrFlatstock;
    }

    private void ResetCoilDetail()
    {
        IsCoilVisible = false;
        CoilNumber = string.Empty;
        CoilQuantityOnHand = string.Empty;
        CoilDescription = string.Empty;
        CoilAverageWeight = string.Empty;
    }

    private async Task LoadCoilAsync()
    {
        if (_state is null)
        {
            return;
        }

        try
        {
            var coil = await _coilAvailabilityService.GetCoilForJobAsync(_state.WorkCenter).ConfigureAwait(true);
            if (!coil.HasCoil || string.IsNullOrWhiteSpace(coil.CoilNumber))
            {
                ResetCoilDetail();
                return;
            }

            IsCoilVisible = true;
            CoilNumber = coil.CoilNumber;
            CoilQuantityOnHand = coil.QuantityOnHand;
            CoilDescription = coil.Description;
            CoilAverageWeight = coil.AverageWeight;
        }
        catch (Exception ex)
        {
            AppLog.Error("NewRequestSummary", ex, "Failed to resolve coil details for the confirm screen.");
            ResetCoilDetail();
        }
    }

    public void OnNavigatedFrom()
    {
    }

    /// <summary>
    /// The job the work center is running now, or <see langword="null"/> when that could not be established.
    /// </summary>
    /// <remarks>
    /// <b>An unreadable store is not a refusal.</b> A read that throws, times out or answers nothing returns null,
    /// which <see cref="NewRequestFlowRules.JobHasChanged"/> treats as no proven change. The submission continues
    /// and nothing new is reported about the failure, so a store hiccup can never stop work the floor can raise
    /// today (FR-002). A provider that was never supplied answers null for the same reason.
    /// </remarks>
    private async Task<string?> ReadCurrentJobIdAsync()
    {
        if (_jobAvailabilityProvider is null || _state is null)
        {
            return null;
        }

        try
        {
            var availability = await _jobAvailabilityProvider
                .GetAvailabilityAsync(_state.WorkCenter)
                .ConfigureAwait(true);
            return availability.WorkOrder;
        }
        catch (Exception ex)
        {
            AppLog.Error(
                "NewRequestSummary",
                ex,
                $"Could not read the current job for work center '{_state.WorkCenter}'; the submission is allowed to continue.");
            return null;
        }
    }

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (_state is null)
        {
            return;
        }

        // Ask the store what job the work center is running now and refuse only on a proven difference (FR-001).
        // `_state.Availability.WorkOrder` is the job the draft was captured against: it is exactly what every draft
        // this state produces writes into its own `ActiveSetupJobId`. A read that fails or answers nothing compares
        // as no change, so it cannot block a submission the floor can raise today (FR-002).
        var currentJobId = await ReadCurrentJobIdAsync().ConfigureAwait(true);
        if (NewRequestFlowRules.JobHasChanged(_state.Availability.WorkOrder, currentJobId))
        {
            StatusMessage = NewRequestFlowRules.JobChangedMessage;
            IsStatusError = true;
            IsStatusVisible = true;
            AppLog.Info(
                "NewRequestSummary",
                $"Submission blocked because work center '{_state.WorkCenter}' now runs job '{currentJobId}' and the draft was captured against job '{_state.Availability.WorkOrder}'.");
            return;
        }

        // What is left is a shape check on the work center alone, which is the one thing this state still has to
        // guarantee before a draft is built: a state that names no real work center has no draft to raise, and
        // `ToDrafts` would read a blank one as work. It deliberately does not consult the job — an absent job is
        // allowed by FR-002, so a job-shaped check here would refuse work the floor can raise today, which is the
        // defect this guard used to have when it was handed the work center twice and compared it with itself.
        var workCenterCheck = NewRequestFlowRules.ValidateSelectedWorkCenter(_state.WorkCenter);
        if (!workCenterCheck.IsValid)
        {
            StatusMessage = workCenterCheck.Message;
            IsStatusError = true;
            IsStatusVisible = true;
            AppLog.Info("NewRequestSummary", $"Submission blocked because the request has no usable work center ('{_state.WorkCenter}').");
            return;
        }

        IsSubmitting = true;
        IsStatusVisible = false;
        try
        {
            var drafts = _state.ToDrafts();
            WaitlistRequestSubmitResult? result = null;
            var raised = 0;

            foreach (var draft in drafts)
            {
                result = await _requestService.SubmitAsync(draft).ConfigureAwait(true);
                if (result.Status != WaitlistRequestSubmitStatus.Success)
                {
                    // A die that could not be raised stops the run rather than being skipped silently: the
                    // operator is told which failure it was, and the entries already raised stand.
                    break;
                }

                raised++;
            }

            if (result is null)
            {
                StatusMessage = "NewRequest_Summary_SubmitFailed.Message".GetLocalizedOrDefault(
                    "The request could not be submitted. Please try again.");
                IsStatusError = true;
                IsStatusVisible = true;
                return;
            }

            if (raised > 1)
            {
                RequestCountText = FormatRequestCount(
                    "NewRequest_Summary.RequestsRaised",
                    "{0} requests were raised — one for each die you chose.",
                    raised);
            }

            switch (result.Status)
            {
                case WaitlistRequestSubmitStatus.Success:
                    NavigateToResult(NewRequestResultPhase.Success, result.Message);
                    break;
                case WaitlistRequestSubmitStatus.DuplicateWarningRequired:
                    NavigateToResult(NewRequestResultPhase.Duplicate, result.Message);
                    break;
                default:
                    NavigateToResult(NewRequestResultPhase.Failure, result.Message);
                    break;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("NewRequestSummary", ex, "Request submission threw an unexpected exception.");
            StatusMessage = "NewRequest_Summary_SubmitFailed.Message".GetLocalizedOrDefault(
                "The request could not be submitted. Please try again.");
            IsStatusError = true;
            IsStatusVisible = true;
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    private void NavigateToResult(NewRequestResultPhase phase, string message)
    {
        if (_state is null)
        {
            return;
        }

        _navigationService.NavigateTo(
            NewRequestStepRoutes.Result,
            new NewRequestResultNavigationData { State = _state, Phase = phase, Message = message });
    }

    /// <summary>
    /// Says how many requests this confirmation will raise, before the operator commits — one per die they chose,
    /// and nothing at all for the ordinary single request (FR-054).
    /// </summary>
    private void AnnounceHowManyRequests(NewRequestFlowState state)
    {
        var count = state.ToDrafts().Count;

        HasMultipleRequests = count > 1;
        RequestCountText = HasMultipleRequests
            ? FormatRequestCount(
                "NewRequest_Summary.MultipleRequests",
                "This will raise {0} requests — one for each die you chose.",
                count)
            : string.Empty;
    }

    private static string FormatRequestCount(string key, string fallback, int count) =>
        string.Format(CultureInfo.CurrentCulture, key.GetLocalizedOrDefault(fallback), count);

    [RelayCommand]
    private void Back()
    {
        _navigationService.GoBack();
    }
}
