using CommunityToolkit.Mvvm.ComponentModel;

using MTM_Waitlist.Module_Shared.Helpers;

namespace MTM_Waitlist.Module_Shared.Models;

public sealed partial class WorkCenterSelectionItem : ObservableObject
{
    private const string DefaultWorkCenterImagePath = ImagePicturePolicy.NoImagePath;

    private bool _isSelected;

    public string WorkCenterName { get; init; } = string.Empty;

    public string ResolvedImagePath { get; init; } = DefaultWorkCenterImagePath;

    public string Building { get; init; } = string.Empty;

    /// <summary>
    /// UTC timestamp of the last setup activity or catalog update for this work center.
    /// Read from <c>setup_workstations_catalog.updated_utc</c>.
    /// </summary>
    public DateTime? LastUpdatedUtc { get; init; }

    public bool HasActiveJob { get; init; }

    /// <summary>
    /// Whether this work centre is designated generic. The New Request step reads it to choose between the generic
    /// flow and the work-order flow (FR-005, FR-010).
    /// </summary>
    public bool IsGeneric { get; init; }

    /// <summary>
    /// Whether the card draws the three job rows. A generic work centre raises requests without a work order, so
    /// there is no job to report and the card says that once instead of printing "None" three times (owner
    /// decision, 2026-12-01).
    /// </summary>
    public bool ShowsAssignedJob => !IsGeneric;

    public string CurrentWorkOrder { get; init; } = string.Empty;

    public string CurrentPartNumber { get; init; } = string.Empty;

    public string CurrentSequenceNumber { get; init; } = string.Empty;

    /// <summary>
    /// Whether this work center is the currently selected card in the selection grid.
    /// Drives the card's selection outline and blue photo frame.
    /// </summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Value-only work order/sequence summary for the grouped card layout.</summary>
    public string CurrentJobSummary => string.IsNullOrWhiteSpace(CurrentWorkOrder)
        ? "None"
        : string.IsNullOrWhiteSpace(CurrentSequenceNumber)
            ? CurrentWorkOrder
            : $"{CurrentWorkOrder}/{CurrentSequenceNumber}";

    /// <summary>Value-only part number summary for the grouped card layout.</summary>
    public string CurrentPartSummary => string.IsNullOrWhiteSpace(CurrentPartNumber)
        ? "None"
        : CurrentPartNumber;

    /// <summary>Local date-and-time label for the "Last Updated" row.</summary>
    public string TitleDisplay => string.IsNullOrWhiteSpace(Building) ? WorkCenterName : $"{WorkCenterName} - {Building}";

    public string LastUpdatedDisplay => LastUpdatedUtc is null
        ? "Never"
        : LastUpdatedUtc.Value.ToLocalTime().ToString("MMM d, yyyy h:mm tt");
}
