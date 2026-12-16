using System.Collections.ObjectModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.GenericRequest.ViewModels;

/// <summary>
/// The summary step: every answer given, so the requester can check the request before raising it.
/// </summary>
public sealed partial class GenericRequestSummaryViewModel : GenericRequestStepViewModel
{
    private readonly IGenericRequestStepData _data;
    private readonly IAigaLabelService? _labelService;
    private AigaLabelResolution? _labelResolution;

    public GenericRequestSummaryViewModel(
        IGenericRequestStepData data,
        IGenericRequestNavigator navigator,
        IAigaLabelService? labelService = null)
        : base(navigator)
    {
        ArgumentNullException.ThrowIfNull(data);

        _data = data;
        _labelService = labelService;
    }

    public override GenericRequestStep Step => GenericRequestStep.Summary;

    public override string TitleKey => "GenericRequest_Summary_Title.Text";

    public override string IntroKey => "GenericRequest_Summary_Intro.Text";

    public override string EmptyKey => "GenericRequest_Summary_Empty.Text";

    public ObservableCollection<GenericRequestSummaryRow> Rows { get; } = new();

    [ObservableProperty]
    public partial bool IsLabelCardVisible { get; set; }

    [ObservableProperty]
    public partial bool CanPrintLabel { get; set; }

    [ObservableProperty]
    public partial string LabelTitleText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LabelStatusText { get; set; } = string.Empty;

    /// <summary>Whether the request is being raised, so the forward button can be held while it is.</summary>
    [ObservableProperty]
    public partial bool IsSubmitting { get; set; }

    /// <summary>
    /// The queue's own reason for refusing the raise, or empty when there is nothing to explain.
    /// </summary>
    /// <remarks>
    /// A refusal is not a failed read, so the frame's own "this step could not be read" would be a lie about a
    /// review that read perfectly well. The store's sentence is what the requester needs, and it is the one thing
    /// that says whether to try again or change the request (FR-018).
    /// </remarks>
    public string UnavailableText => Draft.ResultMessage;

    /// <summary>
    /// Raise the request, then let the flow continue only when the queue accepted it.
    /// </summary>
    /// <remarks>
    /// A refusal keeps the requester on the review with the store's own words and a retry, rather than showing a
    /// result the store never produced (FR-018, FR-029). The retry is the step's ordinary reload, so the review comes
    /// back exactly as it was and the raise can be tried again.
    /// </remarks>
    protected override async Task<bool> PrepareToAdvanceAsync()
    {
        IsSubmitting = true;

        try
        {
            var submission = await _data.SubmitAsync(Draft);

            Draft.ResultPresentation = submission.IsRaised
                ? GenericRequestPresentation.Populated
                : GenericRequestPresentation.Unavailable;
            Draft.ResultAttemptedAtUtc = submission.AttemptedAtUtc;
            Draft.ResultMessage = submission.FailureMessage;
            Draft.ResultWasDuplicate = submission.IsDuplicate;
            Draft.RaisedRequestNumber = submission.RequestId;
            Draft.RaisedRequestCount = submission.RaisedCount;

            if (!submission.IsRaised)
            {
                AttemptedAtUtc = submission.AttemptedAtUtc;
                OnPropertyChanged(nameof(UnavailableText));
                Presentation = GenericRequestPresentation.Unavailable;
            }

            return submission.IsRaised;
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    protected override async Task LoadCoreAsync()
    {
        var availability = await _data.ReadStepAvailabilityAsync(Step);

        Rows.Clear();

        Add("GenericRequest_Summary_WorkCenter.Label", Draft.WorkCenter, GenericRequestSummaryGlyphs.WorkCenter);
        Add("GenericRequest_Summary_Category.Label", Draft.Category, GenericRequestSummaryGlyphs.Category, isPill: true);
        Add("GenericRequest_Summary_Item.Label", Draft.ItemName, GenericRequestSummaryGlyphs.Item);
        Add("GenericRequest_Summary_Answer.Label", Draft.Answer, GenericRequestSummaryGlyphs.Answer);
        Add("GenericRequest_Summary_Part.Label", Draft.PartNumber, GenericRequestSummaryGlyphs.Part, isCopyable: true);

        Add("GenericRequest_Summary_Sequence.Label", Draft.Sequence, GenericRequestSummaryGlyphs.Sequence);
        Add(
            "GenericRequest_Summary_Dunnage.Label",
            Join(Draft.DunnageType, string.IsNullOrWhiteSpace(Draft.DunnageName) ? Draft.DunnagePart : Draft.DunnageName),
            GenericRequestSummaryGlyphs.Dunnage);
        Add("GenericRequest_Summary_Scrap.Label", Draft.ScrapType, GenericRequestSummaryGlyphs.Scrap);

        // A die request may be for several dies, so every one of them is reviewed. A review that showed only the
        // first would understate what is about to be raised (FR-011).
        if (Draft.SelectedDies.Count > 0)
        {
            foreach (var die in Draft.SelectedDies)
            {
                Add("GenericRequest_Summary_Die.Label", $"{die.DieNumber} ({die.LocationText})", GenericRequestSummaryGlyphs.Die);
            }
        }
        else
        {
            Add("GenericRequest_Summary_Die.Label", Draft.DieNumber, GenericRequestSummaryGlyphs.Die);
        }
        Add(
            "GenericRequest_Summary_Estimate.Label",
            Draft.EstimatedMinutes is { } minutes
                ? minutes.ToString("0", CultureInfo.CurrentCulture)
                : string.Empty,
            GenericRequestSummaryGlyphs.Estimate);
        Add(
            "GenericRequest_Summary_Quantity.Label",
            Draft.PartNumber.Length == 0 ? string.Empty : Draft.Quantity.ToString("0.##", CultureInfo.CurrentCulture),
            GenericRequestSummaryGlyphs.Quantity,
            isPill: true);
        Add("GenericRequest_Summary_Description.Label", Draft.Description, GenericRequestSummaryGlyphs.Description);

        OnPropertyChanged(nameof(UnavailableText));
        Apply(availability);

        await ResolveLabelAsync();
    }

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
            AppLog.Error("GenericRequestSummary", exception, "The AIGA label prompt failed.");
        }
    }

    private async Task ResolveLabelAsync()
    {
        ResetLabel();

        // Only a pickup of the work center's finished product carries a production label; a coil, flatstock,
        // component, die or dunnage pickup moves material and has no label to print.
        var isFinishedProductPickup =
            string.Equals(Draft.Category, RequestCategory.Pickup.ToString(), StringComparison.OrdinalIgnoreCase)
            && RequestItemCatalog.IsFinishedProductPickup(Draft.ItemCode);
        if (!isFinishedProductPickup || string.IsNullOrWhiteSpace(Draft.PartNumber))
        {
            return;
        }

        IsLabelCardVisible = true;
        LabelStatusText = AigaLabelPresentation.CheckingMessage;

        if (_labelService is null)
        {
            ApplyLabel(new AigaLabelResolution
            {
                IsAvailable = false,
                UnavailableReason = AigaLabelUnavailableReason.ReadFailed,
                PartNumber = Draft.PartNumber,
            });
            return;
        }

        var workOrder = Draft.JobFill is { IsPartFromJob: true } jobFill ? jobFill.WorkOrder : string.Empty;
        var context = new AigaLabelContext(
            Draft.PartNumber,
            Draft.PartDescription,
            workOrder,
            Draft.Sequence);

        try
        {
            var resolution = await _labelService.ResolveAsync(context);
            ApplyLabel(resolution);
        }
        catch (Exception exception)
        {
            AppLog.Error("GenericRequestSummary", exception, "Resolving the AIGA label card failed.");
            ApplyLabel(new AigaLabelResolution
            {
                IsAvailable = false,
                UnavailableReason = AigaLabelUnavailableReason.ReadFailed,
                PartNumber = Draft.PartNumber,
            });
        }
    }

    private void ResetLabel()
    {
        _labelResolution = null;
        IsLabelCardVisible = false;
        CanPrintLabel = false;
        LabelTitleText = string.Empty;
        LabelStatusText = string.Empty;
    }

    private void ApplyLabel(AigaLabelResolution resolution)
    {
        _labelResolution = resolution;
        CanPrintLabel = resolution.IsAvailable;
        LabelTitleText = resolution.IsAvailable ? resolution.LabelTitle : string.Empty;
        LabelStatusText = resolution.IsAvailable
            ? AigaLabelPresentation.ReadyMessage(resolution)
            : AigaLabelPresentation.UnavailableMessage(resolution.UnavailableReason);
    }

    /// <summary>Add one reviewed answer, drawn as the kind of row its answer deserves.</summary>
    /// <param name="labelKey">The resource key naming the answer.</param>
    /// <param name="value">The answer, which is left off the review when it is empty.</param>
    /// <param name="glyph">The scan aid the row draws before its label.</param>
    /// <param name="isPill">Whether a short answer is drawn as a pill rather than as plain text.</param>
    /// <param name="isCopyable">Whether the answer carries the button that copies it.</param>
    private void Add(string labelKey, string value, string glyph, bool isPill = false, bool isCopyable = false)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        Rows.Add(new GenericRequestSummaryRow(
            labelKey.GetLocalized(),
            value,
            glyph,
            isPill,
            isCopyable,
            ShowsDivider: Rows.Count > 0));
    }

    private static string Join(string first, string second) =>
        string.IsNullOrWhiteSpace(first) ? second
        : string.IsNullOrWhiteSpace(second) ? first
        : $"{first} / {second}";
}
