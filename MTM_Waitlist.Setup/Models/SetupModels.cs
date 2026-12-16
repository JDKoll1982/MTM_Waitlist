using System.Collections.ObjectModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Shared.Helpers;

namespace MTM_Waitlist.Module_Setup.Models;

public enum SetupWorkflowStep
{
    WorkCenterSelection,
    WorkOrderEntry,
    PartSelection,
    SequenceSelection,
    DunnageTypeSelection,
    DunnagePartSelection,
    Review
}

public sealed class SetupWorkflowState : ObservableObject
{
    private string _workOrderInput = string.Empty;
    private string _normalizedWorkOrder = string.Empty;
    private string _validationMessage = string.Empty;
    private string _statusMessage = string.Empty;
    private string _selectedPartNumber = string.Empty;
    private string _selectedSequence = string.Empty;
    private string _selectedDunnageTypeId = string.Empty;
    private string _selectedDunnagePartId = string.Empty;
    private string _selectedWorkCenter = string.Empty;
    private string _selectedScrapType = string.Empty;
    private bool _requiresReplacementConfirmation;
    private bool _hasUnsavedChanges;
    private SetupWorkflowStep _currentStep = SetupWorkflowStep.WorkCenterSelection;

    public ObservableCollection<SetupPartResult> PartResults { get; } = new();

    public ObservableCollection<SetupWorkCenter> WorkCenters { get; } = new();

    public ObservableCollection<SetupSequenceResult> SequenceResults { get; } = new();

    public ObservableCollection<SetupSubordinatePart> SubordinateParts { get; } = new();

    public ObservableCollection<SetupDunnageType> DunnageTypes { get; } = new();

    public ObservableCollection<SetupDunnagePart> DunnageParts { get; } = new();

    public ObservableCollection<SetupDunnagePart> SelectedDunnageParts { get; } = new();

    public ObservableCollection<string> ScrapTypes { get; } = new();

    /// <summary>
    /// Scrap types that differ from <see cref="SelectedScrapType"/> for one operation sequence, keyed by sequence
    /// number. Filled by <see cref="RecordWorkOrderScrapChoice"/>: the sequence that consumes a subordinate part
    /// declaring its own scrap (<c>USER_8 Scrap = ...</c>) keeps that scrap while the other sequences take the pick.
    /// </summary>
    public Dictionary<string, string> ScrapTypeOverridesBySequence { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Records the scrap type the reader picked from the work order check. The pick applies to every sequence
    /// except the ones whose subordinate part names its own scrap in USER_8, which keep that scrap.
    /// </summary>
    public void RecordWorkOrderScrapChoice(IReadOnlyList<SetupScrapNameMatch> matches, string chosenScrapType)
    {
        ScrapTypeOverridesBySequence.Clear();
        var pick = chosenScrapType?.Trim() ?? string.Empty;
        if (matches is null || pick.Length == 0)
        {
            return;
        }

        foreach (var match in matches)
        {
            if (match.Source != SetupScrapNameSource.User8)
            {
                continue;
            }

            var sequence = match.SequenceNumber?.Trim() ?? string.Empty;
            var scrapType = match.ScrapType?.Trim() ?? string.Empty;
            if (sequence.Length == 0 || scrapType.Length == 0
                || string.Equals(scrapType, pick, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ScrapTypeOverridesBySequence.TryAdd(sequence, scrapType);
        }
    }

    public string WorkOrderInput
    {
        get => _workOrderInput;
        set => SetProperty(ref _workOrderInput, value);
    }

    public string NormalizedWorkOrder
    {
        get => _normalizedWorkOrder;
        set => SetProperty(ref _normalizedWorkOrder, value);
    }

    public string ValidationMessage
    {
        get => _validationMessage;
        set => SetProperty(ref _validationMessage, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public string SelectedPartNumber
    {
        get => _selectedPartNumber;
        set => SetProperty(ref _selectedPartNumber, value);
    }

    public string SelectedSequence
    {
        get => _selectedSequence;
        set => SetProperty(ref _selectedSequence, value);
    }

    public string SelectedDunnageTypeId
    {
        get => _selectedDunnageTypeId;
        set => SetProperty(ref _selectedDunnageTypeId, value);
    }

    public string SelectedDunnagePartId
    {
        get => _selectedDunnagePartId;
        set => SetProperty(ref _selectedDunnagePartId, value);
    }

    public string SelectedWorkCenter
    {
        get => _selectedWorkCenter;
        set => SetProperty(ref _selectedWorkCenter, value);
    }

    public string SelectedScrapType
    {
        get => _selectedScrapType;
        set => SetProperty(ref _selectedScrapType, value);
    }

    public bool RequiresReplacementConfirmation
    {
        get => _requiresReplacementConfirmation;
        set => SetProperty(ref _requiresReplacementConfirmation, value);
    }

    public bool HasUnsavedChanges
    {
        get => _hasUnsavedChanges;
        set => SetProperty(ref _hasUnsavedChanges, value);
    }

    public SetupWorkflowStep CurrentStep
    {
        get => _currentStep;
        set => SetProperty(ref _currentStep, value);
    }

    public string SelectedDunnageSummary => SelectedDunnageParts.Count == 0
        ? "None selected"
        : string.Join(", ", SelectedDunnageParts.Select(part => part.WaitlistDisplayName));

    public void UpdateSelectedDunnageSummary()
    {
        OnPropertyChanged(nameof(SelectedDunnageSummary));
    }

    public void Reset()
    {
        WorkOrderInput = string.Empty;
        NormalizedWorkOrder = string.Empty;
        ValidationMessage = string.Empty;
        StatusMessage = string.Empty;
        SelectedPartNumber = string.Empty;
        SelectedSequence = string.Empty;
        SelectedDunnageTypeId = string.Empty;
        SelectedDunnagePartId = string.Empty;
        SelectedWorkCenter = string.Empty;
        SelectedScrapType = string.Empty;
        RequiresReplacementConfirmation = false;
        HasUnsavedChanges = false;
        CurrentStep = SetupWorkflowStep.WorkCenterSelection;

        WorkCenters.Clear();
        PartResults.Clear();
        SequenceResults.Clear();
        SubordinateParts.Clear();
        DunnageTypes.Clear();
        DunnageParts.Clear();
        SelectedDunnageParts.Clear();
        ScrapTypes.Clear();
        ScrapTypeOverridesBySequence.Clear();
        OnPropertyChanged(nameof(SelectedDunnageSummary));
    }
}

public sealed class SetupWorkCenter : ObservableObject
{
    private const string DefaultWorkstationImagePath = ImagePicturePolicy.NoImagePath;

    private bool _isSelected;

    private bool _isGeneric;

    /// <summary>
    /// Whether this workstation is the currently selected card in the selection grid.
    /// Drives the card's selection outline and blue photo frame.
    /// </summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Building { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Whether requests raised at this work center use the generic request flow instead of a work order
    /// (016-generic-wc-request-foundation, FR-001).
    /// </summary>
    /// <remarks>
    /// Read from <c>setup_work_centers_catalog.is_generic</c> and changed only from this screen, under
    /// <c>permission.setup.work_centers</c>. It raises a change notification because the card's badge and the
    /// page's toggle both read it, and clearing the mark has to be visible without a reload (FR-004).
    /// </remarks>
    public bool IsGeneric
    {
        get => _isGeneric;
        set
        {
            if (SetProperty(ref _isGeneric, value))
            {
                // The card swaps its three job rows for the generic statement on this figure, so clearing the mark
                // has to redraw it without a reload (FR-004).
                OnPropertyChanged(nameof(ShowsAssignedJob));
            }
        }
    }

    /// <summary>
    /// Whether the card draws the three job rows. A generic work centre raises requests without a work order, so
    /// there is no job to report and the card says that once instead of printing "None" three times (owner
    /// decision, 2026-12-01).
    /// </summary>
    public bool ShowsAssignedJob => !IsGeneric;

    /// <summary>
    /// Resolved image path for the workstation's work center. Populated by the
    /// view model via <c>IImageLocationService.ResolveWorkCenterImagePathAsync</c>.
    /// Falls back to the packaged default workstation image when unresolved.
    /// </summary>
    public string ImagePath { get; set; } = DefaultWorkstationImagePath;

    public string CurrentWorkOrder { get; set; } = string.Empty;

    public string CurrentPartNumber { get; set; } = string.Empty;

    public string CurrentSequenceNumber { get; set; } = string.Empty;

    /// <summary>
    /// UTC timestamp of the last setup activity or catalog update for this work center.
    /// Read from <c>setup_workstations_catalog.updated_utc</c> and refreshed whenever a
    /// setup is saved for the work center.
    /// </summary>
    public DateTime? LastUpdatedUtc { get; set; }

    public string CurrentJobDisplay => string.IsNullOrWhiteSpace(CurrentWorkOrder)
        ? "Current Job: None"
        : $"Current Job: {CurrentWorkOrder}/{CurrentSequenceNumber}";

    public string CurrentPartDisplay => string.IsNullOrWhiteSpace(CurrentPartNumber)
        ? "Part Number: None"
        : $"Part Number: {CurrentPartNumber}";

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

    public string TitleDisplay => string.IsNullOrWhiteSpace(Building) ? Name : $"{Name} - {Building}";

    /// <summary>Local date-and-time label for the "Last Updated" row.</summary>
    public string LastUpdatedDisplay => LastUpdatedUtc is null
        ? "Never"
        : LastUpdatedUtc.Value.ToLocalTime().ToString("MMM d, yyyy h:mm tt");
}

/// <summary>One recorded setup event for a work center, shown on the Work Center history page.</summary>
public sealed class SetupWorkCenterHistoryEntry
{
    public string EventAction { get; init; } = string.Empty;

    public string WorkOrder { get; init; } = string.Empty;

    public string PartNumber { get; init; } = string.Empty;

    public string SequenceNumber { get; init; } = string.Empty;

    public DateTime? ChangedUtc { get; init; }

    public string ChangedDisplay => ChangedUtc is null
        ? "Unknown"
        : ChangedUtc.Value.ToLocalTime().ToString("MMM d, yyyy h:mm tt");
}

/// <summary>Navigation parameter that tells the history page which work center to show.</summary>
public sealed record SetupWorkCenterHistoryNavigationData(string WorkCenterName, string Building);

public sealed class SetupPartResult
{
    /// <summary>The prefix every automation name on this list is built from.</summary>
    public const string AutomationIdPrefix = "SetupPartSelectionPage_Part";

    public string PartNumber { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string WorkCenter { get; set; } = string.Empty;

    /// <summary>
    /// The part's own picture, resolved by the step before this result reached the list, and the one shared
    /// placeholder when the part cannot be pictured. Never empty, so an unpicturable part is still offered as a
    /// card rather than as a blank space (FR-014, FR-018, FR-023).
    /// </summary>
    public string ImagePath { get; set; } = ImagePicturePolicy.NoImagePath;

    /// <summary>This entry's automation name, unique to the part it offers.</summary>
    public string AutomationId => $"{AutomationIdPrefix}_{PartNumber}";

    /// <summary>The automation name of the picture box inside this entry, unique to the part it offers.</summary>
    public string ImageAutomationId => $"{AutomationIdPrefix}Image_{PartNumber}";

    public string Summary => string.IsNullOrWhiteSpace(Description)
        ? PartNumber
        : $"{PartNumber} | {Description}";
}

public sealed class SetupSequenceResult
{
    public string SequenceNumber { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public bool IsSelected { get; set; }
}

/// <summary>
/// One line of the work-order search results: an open order the setup workflow can start from, with the
/// part, customer and work centre that let an operator recognise it.
/// </summary>
public sealed class SetupWorkOrderSearchResult
{
    /// <summary>The prefix every automation name on this list is built from.</summary>
    public const string AutomationIdPrefix = "SetupWorkOrderSearchDialog_Row";

    /// <summary>The canonical <c>WO-######</c> base id — the value the entry page accepts.</summary>
    public string WorkOrder { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;

    public string PartDescription { get; set; } = string.Empty;

    /// <summary>The customer's real name; empty for a stock order, which has none.</summary>
    public string CustomerName { get; set; } = string.Empty;

    public string WorkCenter { get; set; } = string.Empty;

    /// <summary>The Visual status code as returned: <c>R</c>, <c>U</c> or <c>F</c>.</summary>
    public string Status { get; set; } = string.Empty;

    public DateTimeOffset? WantDate { get; init; }

    /// <summary>The status code spelled out for the screen, or the code itself when it is not one of the three.</summary>
    public string StatusText => Status?.Trim().ToUpperInvariant() switch
    {
        "R" => "Released",
        "U" => "Unreleased",
        "F" => "Firmed",
        var other => other ?? string.Empty,
    };

    /// <summary>The want date as the operator reads dates, or an empty cell when Visual carries none.</summary>
    public string WantDateText => WantDate?.ToLocalTime().ToString("MMM d, yyyy", CultureInfo.CurrentCulture) ?? string.Empty;

    /// <summary>This row's automation name, unique to the order it offers.</summary>
    public string AutomationId => $"{AutomationIdPrefix}_{WorkOrder}";
}

public sealed class SetupSubordinatePart
{
    /// <summary>The prefix every automation name on the review's part rows is built from.</summary>
    public const string AutomationIdPrefix = "SetupReviewPage_SubordinatePart";

    public string Category { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;

    /// <summary>
    /// The part's own picture, resolved by the review step before this row was drawn, and the one shared
    /// placeholder when the part cannot be pictured. Never empty, so a row grouped by family still shows the
    /// part's own picture or the one placeholder rather than family artwork or a blank space (FR-014, FR-018).
    /// </summary>
    public string ImagePath { get; set; } = ImagePicturePolicy.NoImagePath;

    /// <summary>The automation name of the picture box inside this row, unique to the part it offers.</summary>
    public string ImageAutomationId => $"{AutomationIdPrefix}Image_{PartNumber}";

    public string Description { get; set; } = string.Empty;

    public string Location { get; set; } = string.Empty;

    public decimal OnHandQuantity { get; set; }

    public string User8 { get; set; } = string.Empty;

    /// <summary>The subordinate part's Visual <c>USER_10</c> material description, where the plant keeps it.</summary>
    public string User10 { get; set; } = string.Empty;

    /// <summary>The operation sequence this row was read for.</summary>
    public string SequenceNumber { get; set; } = string.Empty;

    /// <summary>
    /// The operation (sequence) a WIP row stands for: the previous production operation the work order's own part
    /// comes from. Empty on every other row, and on a finished-goods row, which has no operation to name.
    /// </summary>
    public string Operation { get; set; } = string.Empty;

    /// <summary>
    /// How many locations the database the row's stock derives from holds the part in — the WIP floor for an
    /// in-process (Yellow) part, Infor Visual for a finished-goods (Green) one, never both. Zero reads
    /// "Unassigned", one names the location in <see cref="Location"/>, more than one reads "Multiple" and is a
    /// link to the locations window.
    /// </summary>
    public int LocationCount { get; set; }

    public string SelectedScrapType { get; set; } = string.Empty;

    public bool IsLowStock { get; set; }

    public bool IsOutOfStock => OnHandQuantity <= 0;

    public string CategoryDisplayName => NormalizeCategory(Category);

    public string CategoryGlyph => Category switch
    {
        "Coil" => "\uEC14",
        "Die" => "\uE7B8",
        "Component" => "\uE8FD",
        "Flatstock" => "\uEECA",
        "WIP" => "\uE895",
        _ => "\uE9CE"
    };

    public string CategoryAccentKey => Category switch
    {
        "Coil" => "Coil",
        "Die" => "Die",
        "Component" => "Component",
        "Flatstock" => "Flatstock",
        "WIP" => "WIP",
        _ => "Other"
    };

    public string StockMessage => IsOutOfStock
        ? "NONE ON HAND!"
        : IsLowStock
            ? "LOW STOCK"
            : "IN STOCK";

    public string StockStateKey => IsOutOfStock
        ? "OutOfStock"
        : IsLowStock
            ? "LowStock"
            : "InStock";

    public string OnHandDisplay => OnHandQuantity.ToString("0.##");

    /// <summary>
    /// Whether the On Hand figure is meaningful for this row.
    /// </summary>
    /// <remarks>
    /// A die is tooling that exists in Visual only so it can be assigned to a part number, so it is never
    /// inventoried: its On Hand is always 0, and rendering "0" reads as a stock-out rather than as "not
    /// tracked at all". The review page hides the figure for dies. This is a display rule only, so the
    /// OnHandQuantity column keeps its shape in the live read and in the mirror.
    /// </remarks>
    public bool ShowsOnHand => !string.Equals(Category, "Die", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the part is held in more than one location of the database its stock derives from.</summary>
    public bool HasMultipleLocations => LocationCount > 1;

    /// <summary>Whether the row names an operation (only a WIP row does).</summary>
    public bool ShowsOperation => !string.IsNullOrWhiteSpace(Operation);

    /// <summary>The automation name of the locations link inside this row.</summary>
    public string LocationLinkAutomationId => $"{AutomationIdPrefix}Location_{PartNumber}";

    /// <summary>Whether the location is a link to the locations window (only when there is more than one).</summary>
    public bool ShowsLocationLink => HasMultipleLocations;

    /// <summary>Whether the location is plain text rather than a link.</summary>
    public bool ShowsLocationText => !HasMultipleLocations;

    public string LocationDisplay => HasMultipleLocations
        ? MultipleLocationsLabel
        : string.IsNullOrWhiteSpace(Location) ? UnassignedLocationLabel : Location;

    private const string MultipleLocationsLabel = "Multiple";

    private const string UnassignedLocationLabel = "Unassigned";

    private static string NormalizeCategory(string category)
    {
        return category switch
        {
            "Flatstock" => "Flat Stock",
            _ => string.IsNullOrWhiteSpace(category) ? "Other" : category
        };
    }

}

public sealed class SetupSubordinatePartGroup
{
    public string Category { get; set; } = string.Empty;

    public IReadOnlyList<SetupSubordinatePart> Parts { get; set; } = Array.Empty<SetupSubordinatePart>();

    public string PartCountLabel => Parts.Count == 1 ? "1 part" : $"{Parts.Count} parts";

    public string CategoryDisplayName => Parts.FirstOrDefault()?.CategoryDisplayName ?? (string.IsNullOrWhiteSpace(Category) ? "Other" : Category);

    public string CategoryGlyph => Parts.FirstOrDefault()?.CategoryGlyph ?? "\uE9CE";

    public string CategoryAccentKey => Parts.FirstOrDefault()?.CategoryAccentKey ?? "Other";
}

public sealed class SetupDunnageType
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string IconGlyph { get; set; } = string.Empty;

    public string ImagePath { get; set; } = string.Empty;

    public bool HasImage => !string.IsNullOrWhiteSpace(ImagePath);
}

public sealed class SetupDunnagePart
{
    private const string NoImagePath = ImagePicturePolicy.NoImagePath;
    private string _waitlistName = string.Empty;

    public string Id { get; set; } = string.Empty;

    public string TypeId { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Whether the receiving store marks this part as a waitlist item.</summary>
    public bool WaitlistItem { get; set; }

    /// <summary>The waitlist display name the receiving store records, trimmed; empty when the part is not a waitlist item.</summary>
    public string WaitlistName
    {
        get => _waitlistName;
        set => _waitlistName = value?.Trim() ?? string.Empty;
    }

    /// <summary>The name a person reads for this part on waitlist surfaces, with a safe fallback only when it is blank.</summary>
    public string WaitlistDisplayName
    {
        get
        {
            if (_waitlistName.Length > 0)
            {
                return _waitlistName;
            }

            var displayName = DisplayName?.Trim() ?? string.Empty;
            return displayName.Length > 0 ? displayName : PartNumber?.Trim() ?? string.Empty;
        }
    }

    /// <summary>Dunnage type display name, populated by the image-search load.</summary>
    public string DunnageTypeName { get; set; } = string.Empty;

    /// <summary>Home location used by the image-search filter (part, type, or location).</summary>
    public string HomeLocation { get; set; } = string.Empty;

    public string ImagePath { get; set; } = string.Empty;

    public string Metadata { get; set; } = string.Empty;

    public bool IsSelectedForPair { get; set; }

    /// <summary>Whether the part has its own image (drives the "Images only" filter and the card image).</summary>
    public bool HasImage => !string.IsNullOrWhiteSpace(ImagePath);

    /// <summary>Whether to show the no-image placeholder glyph in the image-search card.</summary>
    public bool ShowNoImagePlaceholder => !HasImage;

    public string DisplayImagePath => HasImage ? ImagePath : NoImagePath;

    public string ImageFallbackText => HasImage ? string.Empty : "No image available";
}

public sealed class SetupSaveRequest
{
    public string WorkOrder { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;

    public string SequenceNumber { get; set; } = string.Empty;

    public string WorkCenter { get; set; } = string.Empty;

    public string SelectedDunnageTypeId { get; set; } = string.Empty;

    public string SelectedDunnagePartId { get; set; } = string.Empty;

    public string SelectedScrapType { get; set; } = string.Empty;

    public IReadOnlyList<SetupSubordinatePart> SubordinateParts { get; set; } = Array.Empty<SetupSubordinatePart>();

    public IReadOnlyList<SetupDunnagePart> SelectedDunnageParts { get; set; } = Array.Empty<SetupDunnagePart>();

    /// <summary>
    /// Every operation sequence of the work order's part. A save writes the chosen scrap type against each of
    /// them, because the scrap type belongs to the part, not to one operation.
    /// </summary>
    public IReadOnlyList<string> SequenceNumbers { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Per-sequence scrap types that override <see cref="SelectedScrapType"/>: a sequence that consumes a
    /// subordinate part naming its own scrap keeps that scrap while the other sequences take the saved pick.
    /// </summary>
    public IReadOnlyDictionary<string, string> ScrapTypeOverridesBySequence { get; set; } = new Dictionary<string, string>();
}

public sealed class SetupSaveResult
{
    public bool Success { get; set; }

    public bool RequiresReplacementConfirmation { get; set; }

    public string Message { get; set; } = string.Empty;
}

public sealed class SetupLookupResult
{
    public bool Success { get; set; }

    public string Message { get; set; } = string.Empty;

    public IReadOnlyList<SetupPartResult> Parts { get; set; } = Array.Empty<SetupPartResult>();
}

public sealed class SetupSelectionResult
{
    public bool Success { get; set; }

    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// Read model for the latest active setup job row of a work center, including the
/// serialized subordinate/dunnage payloads resolved from
/// <c>setup_active_jobs.subordinate_parts_json</c> /
/// <c>setup_active_jobs.selected_dunnage_parts_json</c>. Backs the Waitlist
/// Category/Item resolver (coil/flatstock/die/component/dunnage/sequence).
/// </summary>
public sealed class SetupActiveJobSnapshot
{
    public string WorkCenter { get; set; } = string.Empty;

    public string WorkOrder { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;

    public string SequenceNumber { get; set; } = string.Empty;

    /// <summary>Subordinate parts with canonical category already applied by the resolver.</summary>
    public IReadOnlyList<SetupSubordinatePart> SubordinateParts
    {
        get => _subordinateParts;
        set
        {
            _subordinateParts = value;
            _realDies = null;
        }
    }

    private IReadOnlyList<SetupSubordinatePart> _subordinateParts = Array.Empty<SetupSubordinatePart>();
    private IReadOnlyList<SetupSubordinatePart>? _realDies;

    public IReadOnlyList<SetupDunnagePart> DunnageParts { get; set; } = Array.Empty<SetupDunnagePart>();

    public IReadOnlyList<SetupSubordinatePart> Coils => Filter("Coil");

    public IReadOnlyList<SetupSubordinatePart> Flatstock => Filter("Flatstock");

    public IReadOnlyList<SetupSubordinatePart> Dies => Filter("Die");

    public IReadOnlyList<SetupSubordinatePart> Components => Filter("Component");

    /// <summary>
    /// The job's <b>real</b> dies — the ones an operator can actually ask for (FR-055).
    /// <para>
    /// <see cref="Dies"/> keeps every row the query returned, including the <c>No Die</c> placeholder a job with
    /// no die comes back with, because the Setup screens show what the job returned. The request workflow must
    /// not: it reads this member, so a job whose only die row is the placeholder is treated as having no die and
    /// is never offered the Die Items.
    /// </para>
    /// </summary>
    public IReadOnlyList<SetupSubordinatePart> RealDies => _realDies ??= Dies
        .Where(die => DieDecisionRules.HasRealDie(die.PartNumber, die.Description))
        .ToArray();

    public SetupSubordinatePart? PrimaryDie => RealDies.FirstOrDefault();

    /// <summary>Die location (Home Location path) read from the die subordinate row's <c>Location</c>.</summary>
    public string DieLocation => PrimaryDie?.Location ?? string.Empty;

    private IReadOnlyList<SetupSubordinatePart> Filter(string category)
        => SubordinateParts
            .Where(part => string.Equals(part.Category, category, StringComparison.OrdinalIgnoreCase))
            .ToArray();
}