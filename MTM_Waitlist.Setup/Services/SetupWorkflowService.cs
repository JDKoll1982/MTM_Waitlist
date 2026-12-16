using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Services;

namespace MTM_Waitlist.Module_Setup.Services;

public sealed class SetupWorkflowService : ISetupWorkflowService
{
    /// <summary>
    /// Canonical "No Scrap" value — a selectable option in the scrap picker that
    /// indicates the job has no scrap. It is a real entry in s_defaultScrapTypes.
    /// The value and the rule live in <see cref="ScrapDecisionRules"/> so Setup and New Request cannot
    /// diverge on what a real scrap decision is (FR-031).
    /// </summary>
    private const string NoScrapValue = ScrapDecisionRules.NoScrap;

    /// <summary>
    /// The picker's list: the workflow's two decision words first, then the shipped scrap types from the one
    /// catalogue the arrangement editor also reads. The two words are not scrap types and never reach an
    /// assignment, which is why they are composed here rather than held in <see cref="ScrapTypeCatalog"/>
    /// (FR-010, FR-011).
    /// </summary>
    private static readonly string[] s_defaultScrapTypes =
    [
        ScrapDecisionRules.RequiredPlaceholder,
        NoScrapValue,
        .. ScrapTypeCatalog.All,
    ];

    private readonly IWorkOrderValidationService _workOrderValidationService;
    private readonly IInforVisualLookupService _lookupService;
    private readonly ISubordinatePartService _subordinatePartService;
    private readonly IDunnageWorkflowService _dunnageWorkflowService;
    private readonly ISetupPersistenceService _persistenceService;
    private readonly ISetupWorkOrderPartStockService _workOrderPartStockService;
    private readonly IDunnagePartLinkService _dunnagePartLinkService;

    public SetupWorkflowState State { get; }

    public bool HasUnsavedChanges => State.HasUnsavedChanges;

    public SetupWorkflowService(
        IWorkOrderValidationService workOrderValidationService,
        IInforVisualLookupService lookupService,
        ISubordinatePartService subordinatePartService,
        IDunnageWorkflowService dunnageWorkflowService,
        ISetupPersistenceService persistenceService,
        SetupWorkflowState state,
        ISetupWorkOrderPartStockService workOrderPartStockService,
        IDunnagePartLinkService dunnagePartLinkService)
    {
        _workOrderValidationService = workOrderValidationService;
        _lookupService = lookupService;
        _subordinatePartService = subordinatePartService;
        _dunnageWorkflowService = dunnageWorkflowService;
        _persistenceService = persistenceService;
        State = state;
        _workOrderPartStockService = workOrderPartStockService;
        _dunnagePartLinkService = dunnagePartLinkService;
    }

    public Task ResetAsync(CancellationToken cancellationToken = default)
    {
        State.Reset();
        return Task.CompletedTask;
    }

    public async Task<SetupLookupResult> SearchWorkOrderAsync(string workOrderInput, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupWorkflow", $"SearchWorkOrderAsync started. Input='{workOrderInput}'.");
        State.WorkOrderInput = workOrderInput;
        State.ValidationMessage = string.Empty;
        State.StatusMessage = string.Empty;

        if (!_workOrderValidationService.TryNormalize(workOrderInput, out var normalizedWorkOrder, out var validationMessage))
        {
            AppLog.Info("SetupWorkflow", $"Work order validation failed. Message='{validationMessage}'.");
            State.ValidationMessage = validationMessage;
            State.CurrentStep = SetupWorkflowStep.WorkOrderEntry;
            return new SetupLookupResult
            {
                Success = false,
                Message = validationMessage
            };
        }

        State.NormalizedWorkOrder = normalizedWorkOrder;
        AppLog.Info("SetupWorkflow", $"Work order normalized to '{normalizedWorkOrder}'. Running lookup.");
        var lookupResult = await _lookupService.LookupWorkOrderAsync(normalizedWorkOrder, cancellationToken);

        if (!lookupResult.Success)
        {
            AppLog.Info("SetupWorkflow", "Lookup failed or unavailable; returning to work order entry step.");
            State.ValidationMessage = string.IsNullOrWhiteSpace(lookupResult.Message)
                ? "Setup_Error.LookupUnavailable".GetLocalized()
                : lookupResult.Message;
            State.CurrentStep = SetupWorkflowStep.WorkOrderEntry;
            return lookupResult;
        }

        cancellationToken.ThrowIfCancellationRequested();

        State.PartResults.Clear();

        foreach (var part in lookupResult.Parts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            State.PartResults.Add(part);
        }

        AppLog.Info("SetupWorkflow", $"Lookup returned {State.PartResults.Count} part(s).");

        if (State.PartResults.Count == 0)
        {
            AppLog.Info("SetupWorkflow", "No matching parts found.");
            var noMatchingPartsMessage = "Setup_WorkOrder_Validation.NoMatchingParts".GetLocalized();
            State.ValidationMessage = string.Equals(noMatchingPartsMessage, "Setup_WorkOrder_Validation.NoMatchingParts", StringComparison.Ordinal)
                ? "No parts were found for this work order."
                : noMatchingPartsMessage;
            State.CurrentStep = SetupWorkflowStep.WorkOrderEntry;
            return new SetupLookupResult
            {
                Success = false,
                Message = State.ValidationMessage
            };
        }

        if (State.PartResults.Count == 1)
        {
            AppLog.Info("SetupWorkflow", "Single part returned; auto-selecting part.");
            await SelectPartAsync(State.PartResults[0].PartNumber, cancellationToken);
        }
        else
        {
            AppLog.Info("SetupWorkflow", "Multiple parts returned; moving to part selection.");
            State.CurrentStep = SetupWorkflowStep.PartSelection;
        }

        State.HasUnsavedChanges = true;

        return lookupResult;
    }

    public async Task<SetupSelectionResult> SelectPartAsync(string partNumber, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupWorkflow", $"SelectPartAsync started. Part='{partNumber}'.");
        cancellationToken.ThrowIfCancellationRequested();
        State.SelectedPartNumber = partNumber;
        if (string.IsNullOrWhiteSpace(State.SelectedWorkCenter))
        {
            State.SelectedWorkCenter = State.PartResults.FirstOrDefault(part => string.Equals(part.PartNumber, partNumber, StringComparison.OrdinalIgnoreCase))?.WorkCenter ?? string.Empty;
        }
        State.SequenceResults.Clear();
        State.SelectedSequence = string.Empty;
        State.DunnageTypes.Clear();
        State.DunnageParts.Clear();
        State.SelectedDunnageParts.Clear();
        State.SelectedDunnagePartId = string.Empty;
        State.SelectedScrapType = string.Empty;
        State.SelectedDunnageTypeId = string.Empty;
        AppLog.Info("SetupWorkflow", "Part selection reset scrap state. SelectedScrapType cleared and dunnage selections reset.");

        var sequences = await _lookupService.GetSequencesAsync(State.NormalizedWorkOrder, partNumber, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var sequence in sequences)
        {
            cancellationToken.ThrowIfCancellationRequested();
            State.SequenceResults.Add(sequence);
        }

        AppLog.Info("SetupWorkflow", $"Sequences loaded for part '{partNumber}'. Count={State.SequenceResults.Count}.");

        if (State.SequenceResults.Count == 0)
        {
            AppLog.Info("SetupWorkflow", "No sequences found; staying on part selection.");
            var noMatchingSequencesMessage = "Setup_Sequence_Validation.NoMatchingSequences".GetLocalized();
            State.StatusMessage = string.Equals(noMatchingSequencesMessage, "Setup_Sequence_Validation.NoMatchingSequences", StringComparison.Ordinal)
                ? "No operations were found for the selected part."
                : noMatchingSequencesMessage;
            State.CurrentStep = SetupWorkflowStep.PartSelection;
            return new SetupSelectionResult { Success = false, Message = State.StatusMessage };
        }

        State.CurrentStep = SetupWorkflowStep.SequenceSelection;
        AppLog.Info("SetupWorkflow", "Part selection completed; moving to sequence selection.");
        State.StatusMessage = string.Empty;
        State.HasUnsavedChanges = true;
        return new SetupSelectionResult { Success = true };
    }

    public async Task<SetupSelectionResult> SelectSequenceAsync(string sequenceNumber, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupWorkflow", $"SelectSequenceAsync started. Sequence='{sequenceNumber}'.");
        cancellationToken.ThrowIfCancellationRequested();
        State.SelectedSequence = sequenceNumber;
        State.SubordinateParts.Clear();
        State.DunnageTypes.Clear();
        State.DunnageParts.Clear();
        State.SelectedDunnageParts.Clear();
        State.SelectedDunnagePartId = string.Empty;

        var subordinateParts = await _subordinatePartService.GetSubordinatePartsAsync(
            State.NormalizedWorkOrder,
            State.SelectedPartNumber,
            sequenceNumber,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        // The work order's own part (the WIP row) takes its operation and its stock from the database that owns it
        // at this operation: the WIP floor for an in-process/outside-service (Yellow) part, Infor Visual for a
        // finished-goods (Green) one.
        await _workOrderPartStockService
            .ApplyWorkOrderPartStockAsync(
                State.NormalizedWorkOrder,
                State.SelectedPartNumber,
                sequenceNumber,
                subordinateParts,
                cancellationToken)
            .ConfigureAwait(true);
        foreach (var subordinatePart in subordinateParts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            State.SubordinateParts.Add(subordinatePart);
        }

        AppLog.Info("SetupWorkflow", $"Subordinate parts loaded. Count={State.SubordinateParts.Count}.");
        var user8Samples = State.SubordinateParts
            .Select(part => part.User8?.Trim())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToArray();
        AppLog.Info("SetupWorkflow", $"Subordinate USER_8 snapshot. NonEmptyCount={user8Samples.Length}, Samples='{string.Join(" | ", user8Samples)}'.");

        EnsureDefaultScrapTypes();
        AppLog.Info("SetupWorkflow", $"Preparing scrap rehydrate. WO='{State.NormalizedWorkOrder}', Part='{State.SelectedPartNumber}', Sequence='{sequenceNumber}', CurrentSelectedScrap='{State.SelectedScrapType}', ScrapTypeCount={State.ScrapTypes.Count}.");
        await RehydrateOrSuggestScrapTypeAsync(sequenceNumber, cancellationToken).ConfigureAwait(true);
        AppLog.Info("SetupWorkflow", $"Scrap selection after rehydrate. SelectedScrapType='{State.SelectedScrapType}', ScrapTypeCount={State.ScrapTypes.Count}, ScrapTypes='{string.Join(" | ", State.ScrapTypes)}'.");

        var dunnageTypes = await _dunnageWorkflowService.GetDunnageTypesAsync(
            State.SelectedPartNumber,
            sequenceNumber,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var dunnageType in dunnageTypes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            State.DunnageTypes.Add(dunnageType);
        }

        AppLog.Info("SetupWorkflow", $"Dunnage types loaded. Count={State.DunnageTypes.Count}.");

        var savedAssignments = await _persistenceService
            .LoadSavedDunnageAssignmentsAsync(State.NormalizedWorkOrder, State.SelectedPartNumber, sequenceNumber, cancellationToken)
            .ConfigureAwait(true);

        cancellationToken.ThrowIfCancellationRequested();
        State.SelectedDunnageParts.Clear();
        foreach (var assignment in savedAssignments)
        {
            cancellationToken.ThrowIfCancellationRequested();
            State.SelectedDunnageParts.Add(assignment);
        }
        State.UpdateSelectedDunnageSummary();
        AppLog.Info("SetupWorkflow", $"Saved dunnage assignments rehydrated. Count={State.SelectedDunnageParts.Count}.");

        State.CurrentStep = SetupWorkflowStep.DunnageTypeSelection;
        AppLog.Info("SetupWorkflow", "Sequence selection completed; moving to dunnage type selection.");
        State.HasUnsavedChanges = true;
        return new SetupSelectionResult { Success = true };
    }

    public async Task<SetupSelectionResult> SelectDunnageTypeAsync(string dunnageTypeId, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupWorkflow", $"SelectDunnageTypeAsync started. DunnageTypeId='{dunnageTypeId}'.");
        State.SelectedDunnageTypeId = dunnageTypeId;
        State.DunnageParts.Clear();

        var dunnageParts = await _dunnageWorkflowService.GetDunnagePartsAsync(
            dunnageTypeId,
            State.SelectedPartNumber,
            State.SelectedSequence,
            cancellationToken);

        foreach (var dunnagePart in dunnageParts)
        {
            State.DunnageParts.Add(dunnagePart);
        }

        AppLog.Info("SetupWorkflow", $"Dunnage parts loaded for type '{dunnageTypeId}'. Count={State.DunnageParts.Count}.");

        State.CurrentStep = SetupWorkflowStep.DunnagePartSelection;
        AppLog.Info("SetupWorkflow", "Dunnage type selection completed; moving to dunnage part selection.");
        State.HasUnsavedChanges = true;
        return new SetupSelectionResult { Success = true };
    }

    public Task<SetupSelectionResult> SelectDunnagePartAsync(string dunnagePartId, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupWorkflow", $"SelectDunnagePartAsync started. DunnagePartId='{dunnagePartId}'.");
        State.SelectedDunnagePartId = dunnagePartId;

        var selectedPart = State.DunnageParts.FirstOrDefault(part => string.Equals(part.Id, dunnagePartId, StringComparison.OrdinalIgnoreCase));
        if (selectedPart is not null)
        {
            if (!State.SelectedDunnageParts.Any(part => string.Equals(part.Id, selectedPart.Id, StringComparison.OrdinalIgnoreCase)))
            {
                State.SelectedDunnageParts.Add(selectedPart);
            }
        }

        State.UpdateSelectedDunnageSummary();
        State.CurrentStep = SetupWorkflowStep.DunnageTypeSelection;
        AppLog.Info("SetupWorkflow", $"Dunnage part selection completed; returning to dunnage pair screen. Summary='{State.SelectedDunnageSummary}'.");
        State.HasUnsavedChanges = true;

        return Task.FromResult(new SetupSelectionResult { Success = true });
    }

    public async Task<SetupSelectionResult> AddDunnagePartToPairAsync(SetupDunnagePart part, CancellationToken cancellationToken = default)
    {
        if (part is null || string.IsNullOrWhiteSpace(part.Id))
        {
            AppLog.Info("SetupWorkflow", "AddDunnagePartToPairAsync rejected a null/empty part.");
            return new SetupSelectionResult
            {
                Success = false,
                Message = "A dunnage part must be selected before adding it to the job."
            };
        }

        AppLog.Info("SetupWorkflow", $"AddDunnagePartToPairAsync started. DunnagePartId='{part.Id}'.");

        if (!State.SelectedDunnageParts.Any(existing => string.Equals(existing.Id, part.Id, StringComparison.OrdinalIgnoreCase)))
        {
            State.SelectedDunnageParts.Add(part);
        }

        // The linked non-inventoried parts are one hop only: a linked part's own links are not followed, and a
        // link is one way, so adding the linked part on its own does not bring the source with it. The link read
        // resumes on the caller's context on purpose: the pair list is bound to the screen, so adding a linked
        // part to it from a worker thread ends the process.
        var linkedParts = await GetLinkedDunnagePartsAsync(part, cancellationToken).ConfigureAwait(true);
        foreach (var linkedPart in linkedParts)
        {
            if (!State.SelectedDunnageParts.Any(existing => string.Equals(existing.Id, linkedPart.Id, StringComparison.OrdinalIgnoreCase)))
            {
                State.SelectedDunnageParts.Add(linkedPart);
            }
        }

        State.SelectedDunnagePartId = part.Id;
        State.UpdateSelectedDunnageSummary();
        State.CurrentStep = SetupWorkflowStep.DunnageTypeSelection;
        State.HasUnsavedChanges = true;
        AppLog.Info("SetupWorkflow", $"AddDunnagePartToPairAsync completed. Part='{part.Id}', LinkedAdded={linkedParts.Count}, PairCount={State.SelectedDunnageParts.Count}, Summary='{State.SelectedDunnageSummary}'.");

        var message = linkedParts.Count == 0
            ? $"Dunnage part '{part.WaitlistDisplayName}' added to the job."
            : $"Dunnage part '{part.WaitlistDisplayName}' added to the job, with linked dunnage: {string.Join(", ", linkedParts.Select(linked => linked.WaitlistDisplayName))}.";

        return new SetupSelectionResult
        {
            Success = true,
            Message = message
        };
    }

    /// <summary>
    /// Reads the dunnage parts linked to the given source part, one hop, mapped to the pair's part shape. A link
    /// read that fails does not stop the selected part being added: the error is recorded and no linked parts are
    /// added with it.
    /// </summary>
    private async Task<IReadOnlyList<SetupDunnagePart>> GetLinkedDunnagePartsAsync(
        SetupDunnagePart source,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(source.Id, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var sourceId)
            || sourceId <= 0)
        {
            return Array.Empty<SetupDunnagePart>();
        }

        try
        {
            var links = await _dunnagePartLinkService.GetLinksAsync(cancellationToken).ConfigureAwait(true);
            var linkedIds = links
                .Where(link => link.SourceDunnagePartId == sourceId)
                .Select(link => link.LinkedDunnagePartId)
                .Where(linkedId => linkedId > 0 && linkedId != sourceId)
                .Distinct()
                .ToArray();

            if (linkedIds.Length == 0)
            {
                return Array.Empty<SetupDunnagePart>();
            }

            var catalogue = await _dunnageWorkflowService.GetAllDunnagePartsAsync(cancellationToken).ConfigureAwait(true);
            var linkedParts = new List<SetupDunnagePart>();
            foreach (var linkedId in linkedIds)
            {
                var linkedPart = catalogue.FirstOrDefault(item =>
                    int.TryParse(item.Id, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var itemId)
                    && itemId == linkedId);
                if (linkedPart is not null)
                {
                    linkedParts.Add(linkedPart);
                }
            }

            return linkedParts;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error("SetupWorkflow", ex, $"Reading the dunnage parts linked to '{source.Id}' failed; the selected part is added without its linked parts.");
            return Array.Empty<SetupDunnagePart>();
        }
    }

    public Task<SetupSelectionResult> RemoveDunnagePartAsync(string dunnagePartId, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupWorkflow", $"RemoveDunnagePartAsync started. DunnagePartId='{dunnagePartId}'.");

        var existingPart = State.SelectedDunnageParts.FirstOrDefault(part => string.Equals(part.Id, dunnagePartId, StringComparison.OrdinalIgnoreCase));
        if (existingPart is null)
        {
            return Task.FromResult(new SetupSelectionResult
            {
                Success = false,
                Message = "Selected dunnage part was not found in the pair assignment."
            });
        }

        _ = State.SelectedDunnageParts.Remove(existingPart);
        if (string.Equals(State.SelectedDunnagePartId, dunnagePartId, StringComparison.OrdinalIgnoreCase))
        {
            State.SelectedDunnagePartId = string.Empty;
        }

        State.UpdateSelectedDunnageSummary();
        State.HasUnsavedChanges = true;
        return Task.FromResult(new SetupSelectionResult { Success = true });
    }

    public Task<SetupSelectionResult> RemoveAllDunnageForTypeAsync(string dunnageTypeId, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupWorkflow", $"RemoveAllDunnageForTypeAsync started. DunnageTypeId='{dunnageTypeId}'.");

        var removedCount = 0;
        for (var index = State.SelectedDunnageParts.Count - 1; index >= 0; index--)
        {
            if (string.Equals(State.SelectedDunnageParts[index].TypeId, dunnageTypeId, StringComparison.OrdinalIgnoreCase))
            {
                State.SelectedDunnageParts.RemoveAt(index);
                removedCount++;
            }
        }

        if (removedCount > 0 && State.DunnageParts.All(part => !string.Equals(part.Id, State.SelectedDunnagePartId, StringComparison.OrdinalIgnoreCase)))
        {
            State.SelectedDunnagePartId = string.Empty;
        }

        State.UpdateSelectedDunnageSummary();
        State.HasUnsavedChanges = true;
        return Task.FromResult(new SetupSelectionResult
        {
            Success = true,
            Message = removedCount == 0
                ? "No assigned dunnage parts were found for this type."
                : $"Removed {removedCount} dunnage assignment(s) for this type."
        });
    }

    public Task<SetupSelectionResult> ClearAllDunnageForPairAsync(CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupWorkflow", "ClearAllDunnageForPairAsync started.");

        State.SelectedDunnageParts.Clear();
        State.SelectedDunnagePartId = string.Empty;
        State.UpdateSelectedDunnageSummary();
        State.HasUnsavedChanges = true;

        return Task.FromResult(new SetupSelectionResult
        {
            Success = true,
            Message = "Cleared all dunnage assignments for this part/sequence pair."
        });
    }

    public async Task<SetupSaveResult> SaveAsync(bool forceReplace = false, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupWorkflow", $"SaveAsync started. ForceReplace={forceReplace}. WO='{State.NormalizedWorkOrder}', Part='{State.SelectedPartNumber}', Sequence='{State.SelectedSequence}', WorkCenter='{State.SelectedWorkCenter}'.");
        AppLog.Info("SetupWorkflow", $"Scrap state before save. SelectedScrapType='{State.SelectedScrapType}', ScrapTypeCount={State.ScrapTypes.Count}, SubordinatePartCount={State.SubordinateParts.Count}.");
        var selectedPart = State.PartResults.FirstOrDefault(part => string.Equals(part.PartNumber, State.SelectedPartNumber, StringComparison.OrdinalIgnoreCase));
        var request = new SetupSaveRequest
        {
            WorkOrder = State.NormalizedWorkOrder,
            PartNumber = State.SelectedPartNumber,
            SequenceNumber = State.SelectedSequence,
            WorkCenter = string.IsNullOrWhiteSpace(State.SelectedWorkCenter)
                ? (selectedPart?.WorkCenter ?? string.Empty)
                : State.SelectedWorkCenter,
            SelectedDunnageTypeId = State.SelectedDunnageTypeId,
            SelectedDunnagePartId = State.SelectedDunnagePartId,
            SelectedScrapType = State.SelectedScrapType,
            SubordinateParts = State.SubordinateParts
                .Select(part => new SetupSubordinatePart
                {
                    Category = part.Category,
                    PartNumber = part.PartNumber,
                    Description = part.Description,
                    Location = part.Location,
                    OnHandQuantity = part.OnHandQuantity,
                    IsLowStock = part.IsLowStock,
                    User8 = part.User8,
                    User10 = part.User10,
                    SequenceNumber = part.SequenceNumber,
                    SelectedScrapType = State.SelectedScrapType,
                })
                .ToArray(),
            SelectedDunnageParts = State.SelectedDunnageParts.ToArray(),
            SequenceNumbers = State.SequenceResults
                .Select(result => result.SequenceNumber?.Trim() ?? string.Empty)
                .Where(sequence => sequence.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            ScrapTypeOverridesBySequence = new Dictionary<string, string>(State.ScrapTypeOverridesBySequence, StringComparer.OrdinalIgnoreCase),
        };

        State.SelectedWorkCenter = request.WorkCenter;
        var requestScrapValues = request.SubordinateParts
            .Select(part => part.SelectedScrapType?.Trim())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        AppLog.Info("SetupWorkflow", $"Save request scrap payload. RequestSelectedScrapType='{request.SelectedScrapType}', DistinctSubordinateScrapCount={requestScrapValues.Length}, DistinctSubordinateScrapValues='{string.Join(" | ", requestScrapValues)}'.");
        AppLog.Info("SetupWorkflow", "Save request assembled and dispatched to persistence service.");
        var result = await _persistenceService.SaveAsync(request, forceReplace, cancellationToken).ConfigureAwait(true);
        AppLog.Info("SetupWorkflow", $"SaveAsync result received. Success={result.Success}, RequiresReplacementConfirmation={result.RequiresReplacementConfirmation}, Message='{result.Message}'.");
        State.HasUnsavedChanges = !(result.Success && !result.RequiresReplacementConfirmation);
        return result;
    }

    public async Task<SetupScrapCheckResult> CheckWorkOrderScrapAsync(CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupWorkflow", $"CheckWorkOrderScrapAsync started. WO='{State.NormalizedWorkOrder}', Part='{State.SelectedPartNumber}'.");
        if (string.IsNullOrWhiteSpace(State.NormalizedWorkOrder) || string.IsNullOrWhiteSpace(State.SelectedPartNumber))
        {
            return new SetupScrapCheckResult
            {
                Status = SetupScrapCheckStatus.Failed,
                Message = "Open a work order and part before checking the work order for a scrap name.",
            };
        }

        var sequences = State.SequenceResults
            .Select(result => result.SequenceNumber?.Trim() ?? string.Empty)
            .Where(sequence => sequence.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (sequences.Length == 0)
        {
            var loaded = await _lookupService
                .GetSequencesAsync(State.NormalizedWorkOrder, State.SelectedPartNumber, cancellationToken)
                .ConfigureAwait(true);
            sequences = loaded
                .Select(result => result.SequenceNumber?.Trim() ?? string.Empty)
                .Where(sequence => sequence.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        if (sequences.Length == 0)
        {
            return new SetupScrapCheckResult
            {
                Status = SetupScrapCheckStatus.Failed,
                Message = "No operations were found for this part, so there are no subordinate parts to check.",
            };
        }

        // The whole work order: every operation's own subordinate parts (and the WIP each one consumes).
        var parts = new List<SetupSubordinatePart>();
        foreach (var sequence in sequences)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rows = await _subordinatePartService
                .GetSubordinatePartsAsync(State.NormalizedWorkOrder, State.SelectedPartNumber, sequence, cancellationToken)
                .ConfigureAwait(true);
            parts.AddRange(rows);
        }

        AppLog.Info("SetupWorkflow", $"CheckWorkOrderScrapAsync read subordinate parts. SequenceCount={sequences.Length}, PartRowCount={parts.Count}.");

        if (parts.Count == 0)
        {
            return new SetupScrapCheckResult
            {
                Status = SetupScrapCheckStatus.NoSubordinateParts,
                Message = "No subordinate parts were found on this work order.",
            };
        }

        var matches = ScrapNameMatcher.Match(parts, State.ScrapTypes);
        if (matches.Count == 0)
        {
            return new SetupScrapCheckResult
            {
                Status = SetupScrapCheckStatus.NoMatches,
                Matches = matches,
                Message = "No scrap name was found on the work order's subordinate parts.",
            };
        }

        return new SetupScrapCheckResult
        {
            Status = SetupScrapCheckStatus.Matched,
            Matches = matches,
            Message = $"Found {matches.Count} scrap name match(es) on the work order's subordinate parts. Pick the scrap type to use.",
        };
    }

    private void EnsureDefaultScrapTypes()
    {
        var initialCount = State.ScrapTypes.Count;
        var defaults = s_defaultScrapTypes;
        if (State.ScrapTypes.Count == 0)
        {
            foreach (var value in defaults)
            {
                State.ScrapTypes.Add(value);
            }

            AppLog.Info("SetupWorkflow", $"Default scrap types initialized. Added={defaults.Length}, FinalCount={State.ScrapTypes.Count}, Values='{string.Join(" | ", State.ScrapTypes)}'.");

            return;
        }

        foreach (var value in defaults)
        {
            if (!State.ScrapTypes.Any(existing => string.Equals(existing, value, StringComparison.OrdinalIgnoreCase)))
            {
                State.ScrapTypes.Add(value);
            }
        }

        var addedCount = State.ScrapTypes.Count - initialCount;
        AppLog.Info("SetupWorkflow", $"Default scrap type merge completed. Added={addedCount}, FinalCount={State.ScrapTypes.Count}, Values='{string.Join(" | ", State.ScrapTypes)}'.");
    }

    private async Task RehydrateOrSuggestScrapTypeAsync(string sequenceNumber, CancellationToken cancellationToken)
    {
        AppLog.Info("SetupWorkflow", $"Scrap rehydrate started. WO='{State.NormalizedWorkOrder}', Part='{State.SelectedPartNumber}', Sequence='{sequenceNumber}'.");
        var savedScrapType = await _persistenceService
            .LoadSavedScrapTypeAsync(State.NormalizedWorkOrder, State.SelectedPartNumber, sequenceNumber, cancellationToken)
            .ConfigureAwait(true);

        if (!string.IsNullOrWhiteSpace(savedScrapType))
        {
            var existing = State.ScrapTypes.FirstOrDefault(value => string.Equals(value, savedScrapType, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                // A saved scrap type not already in the list (e.g. a custom value) is
                // added so it remains selectable. "No Scrap" is a default entry, so it
                // is found by the existing lookup above and never re-added.
                State.ScrapTypes.Add(savedScrapType);
                State.SelectedScrapType = savedScrapType;
                AppLog.Info("SetupWorkflow", $"Saved scrap type not found in list; appended new value. SavedValue='{savedScrapType}'.");
            }
            else
            {
                State.SelectedScrapType = existing;
            }

            AppLog.Info("SetupWorkflow", $"Scrap type rehydrated from saved metadata. Sequence='{sequenceNumber}', Value='{State.SelectedScrapType}'.");

            return;
        }

        State.SelectedScrapType = s_defaultScrapTypes[0];
        AppLog.Info("SetupWorkflow", $"No saved scrap type found. Defaulting to required placeholder. Sequence='{sequenceNumber}', Value='{State.SelectedScrapType}'.");
    }
}
