using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;

namespace MTM_Waitlist.Module_Settings.Services;

/// <summary>
/// End-to-end FG / WIP / Outside Service resolution for a finished-product part on a work center's active setup
/// job. Shape 10 (<c>part_sequences</c>) supplies the part's available sequences and the shared
/// <see cref="PartProcessResolver"/> applies the plant rule: a next resource <c>OUTSIDE_SERVICE</c> is outside
/// service even on the last sequence; otherwise the last sequence is finished goods; every other sequence is work
/// in process. Shape 5
/// supplies the part's type and the floor read supplies only whether non-conforming stock exists — NCM stock never
/// changes the part number's process.
/// </summary>
public sealed class RequestDispositionResolver
{
    private readonly IVisualReadFallback<VisualDispositionInputRequest, VisualDispositionInputRow> _dispositionInputFallback;
    private readonly IVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow> _partSequences;
    private readonly WipFloorInventoryService _wipFloorInventoryService;
    private readonly IPartClassificationProvider _partClassifications;

    /// <summary>Creates the resolver.</summary>
    /// <param name="dispositionInputFallback">Shape 5, disposition input.</param>
    /// <param name="partSequences">Shape 10, the part's available sequences.</param>
    /// <param name="wipFloorInventoryService">The floor/WIP half, which stays always live (FR-018).</param>
    /// <param name="partClassifications">The plant's part-classification codes, which name what kind a part is.</param>
    public RequestDispositionResolver(
        IVisualReadFallback<VisualDispositionInputRequest, VisualDispositionInputRow> dispositionInputFallback,
        IVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow> partSequences,
        WipFloorInventoryService wipFloorInventoryService,
        IPartClassificationProvider partClassifications)
    {
        ArgumentNullException.ThrowIfNull(dispositionInputFallback);
        ArgumentNullException.ThrowIfNull(partSequences);
        ArgumentNullException.ThrowIfNull(wipFloorInventoryService);
        ArgumentNullException.ThrowIfNull(partClassifications);

        _dispositionInputFallback = dispositionInputFallback;
        _partSequences = partSequences;
        _wipFloorInventoryService = wipFloorInventoryService;
        _partClassifications = partClassifications;
    }

    /// <summary>
    /// Resolves the classifier input (and then the disposition) for a part on a work order, using the
    /// Infor snapshot primarily and the floor snapshot as fallback/cross-check.
    /// </summary>
    public async Task<RequestDispositionClassifier.DispositionInput> GetDispositionInputAsync(
        string? workOrder,
        string? partNumber,
        string? workCenter = null,
        CancellationToken cancellationToken = default)
    {
        var (inforRow, floorSnapshot) = await ReadAsync(workOrder, partNumber, workCenter, cancellationToken).ConfigureAwait(false);

        return RequestDispositionMapper.BuildDispositionInput(inforRow, floorSnapshot);
    }

    /// <summary>Resolves and classifies a part into a <see cref="RequestDisposition"/>.</summary>
    public async Task<RequestDisposition> GetDispositionAsync(
        string? workOrder,
        string? partNumber,
        string? workCenter = null,
        CancellationToken cancellationToken = default)
    {
        var classification = await GetClassificationAsync(workOrder, partNumber, workCenter, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return classification.Disposition;
    }

    /// <summary>
    /// Resolves the job's production disposition from the part's available sequences (next resource
    /// <c>OUTSIDE_SERVICE</c> = outside service even on the last sequence, otherwise last = finished goods and
    /// every other sequence = work in process), the part's own
    /// <b>type</b>, whether the job's next step is outside service, and the independent NCM floor signal.
    /// </summary>
    /// <param name="workOrder">The active job's work order.</param>
    /// <param name="partNumber">The job's part number.</param>
    /// <param name="workCenter">The requesting work center.</param>
    /// <param name="sequence">The active job's sequence; the row the sequence rule reads.</param>
    /// <param name="cancellationToken">Cancels the reads.</param>
    public async Task<RequestJobClassification> GetClassificationAsync(
        string? workOrder,
        string? partNumber,
        string? workCenter = null,
        string? sequence = null,
        CancellationToken cancellationToken = default)
    {
        var (inforRow, floorSnapshot) = await ReadAsync(workOrder, partNumber, workCenter, cancellationToken).ConfigureAwait(false);

        var input = RequestDispositionMapper.BuildDispositionInput(inforRow, floorSnapshot);

        var partType = RequestPartTypeClassifier.Classify(
            new RequestPartTypeClassifier.PartTypeInput(
                inforRow?.ProductCode,
                inforRow?.CommodityCode,
                partNumber,
                inforRow?.PartDescription),
            _partClassifications.Current);

        var process = await ClassifyProcessAsync(partNumber, sequence, workOrder, cancellationToken).ConfigureAwait(false);
        var disposition = process switch
        {
            PartProcessKind.FinishedGoods => RequestDisposition.FinishedGoods,
            PartProcessKind.WorkInProcess or PartProcessKind.OutsideService => RequestDisposition.WorkInProcess,
            _ => RequestDisposition.Unknown,
        };

        return new RequestJobClassification(
            disposition,
            partType,
            process == PartProcessKind.OutsideService,
            disposition,
            input.HasNonConformingStock);
    }

    private async Task<PartProcessKind> ClassifyProcessAsync(
        string? partNumber,
        string? sequence,
        string? workOrder,
        CancellationToken cancellationToken)
    {
        var normalizedPart = (partNumber ?? string.Empty).Trim();
        if (normalizedPart.Length == 0)
        {
            return PartProcessKind.Unknown;
        }

        try
        {
            var rows = await _partSequences
                .ReadAsync(new VisualPartSequencesRequest(normalizedPart), cancellationToken)
                .ConfigureAwait(false);

            var candidates = (rows ?? Array.Empty<VisualPartSequencesRow>())
                .Where(row => row is not null)
                .Select(row => new AigaLabelSequenceCandidate
                {
                    Sequence = row.Sequence,
                    OperationStatus = row.OperationStatus,
                    IsLastOperation = row.IsLastOperation != 0,
                    NextSequence = row.NextSequence,
                    NextResource = row.NextResource,
                    NextResourceId = row.NextResourceId,
                    WorkOrderType = row.WorkOrderType,
                    WorkOrderBaseId = row.WorkOrderBaseId,
                    WorkOrderLotId = row.WorkOrderLotId,
                    WorkOrderSplitId = row.WorkOrderSplitId,
                    WorkOrderSubId = row.WorkOrderSubId,
                    CancelledOnly = row.CancelledOnly,
                })
                .ToList();

            return PartProcessResolver.Resolve(candidates, sequence, workOrder);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AppLog.Error(
                "RequestDisposition",
                ex,
                $"The sequences for part '{normalizedPart}' could not be read, so its process state is unknown.");
            return PartProcessKind.Unknown;
        }
    }

    /// <summary>
    /// Reads the Visual row and the floor buckets once. A failed Visual read is logged and answers nothing rather
    /// than taking the caller down: the cache is never substituted for a genuine read failure (FR-024).
    /// </summary>
    private async Task<(InforDispositionRow? InforRow, WipFloorQuantitySnapshot? FloorSnapshot)> ReadAsync(
        string? workOrder,
        string? partNumber,
        string? workCenter,
        CancellationToken cancellationToken)
    {
        var normalizedPart = (partNumber ?? string.Empty).Trim();

        InforDispositionRow? inforRow = null;
        if (!string.IsNullOrWhiteSpace(normalizedPart))
        {
            try
            {
                var rows = await _dispositionInputFallback
                    .ReadAsync(
                        new VisualDispositionInputRequest(workOrder ?? string.Empty, normalizedPart, (workCenter ?? string.Empty).Trim()),
                        cancellationToken)
                    .ConfigureAwait(false);

                inforRow = ToInforRow(rows.FirstOrDefault());
            }
            catch (Exception ex)
            {
                // A failed Visual read must not take down disposition resolution - the floor snapshot is
                // still usable. Note the cache is never substituted for a genuine read failure (FR-024).
                AppLog.Error("RequestDisposition", ex, $"Disposition input read failed for part '{normalizedPart}'.");
            }
        }

        var floorSnapshot = await _wipFloorInventoryService.GetFloorSnapshotAsync(normalizedPart, cancellationToken).ConfigureAwait(false);

        return (inforRow, floorSnapshot);
    }

    /// <summary>
    /// Bridges the shape's row onto the existing mapper input. The status code is carried through
    /// uninterpreted: <c>RequestDispositionStatusCodes</c> remains the only authority over what a
    /// status means (FR-018).
    /// </summary>
    private static InforDispositionRow? ToInforRow(VisualDispositionInputRow? row)
    {
        if (row is null)
        {
            return null;
        }

        return new InforDispositionRow
        {
            WorkOrderStatus = string.IsNullOrWhiteSpace(row.WorkOrderStatus) ? null : row.WorkOrderStatus,
            OpenWorkOrderQuantity = row.OpenWorkOrderQuantity,
            FinishedGoodsQuantity = row.FinishedGoodsQuantity,
            HasOutsideVendorOperation = row.HasOutsideVendorOperation,
            NextOperationResourceId = string.IsNullOrWhiteSpace(row.NextOperationResourceId)
                ? null
                : row.NextOperationResourceId,
            HasRemainingOperation = row.HasRemainingOperation,
            HasCustomerDemand = row.HasCustomerDemand,
            ProductCode = string.IsNullOrWhiteSpace(row.ProductCode) ? null : row.ProductCode,
            CommodityCode = string.IsNullOrWhiteSpace(row.CommodityCode) ? null : row.CommodityCode,
            PartDescription = string.IsNullOrWhiteSpace(row.PartDescription) ? null : row.PartDescription,
        };
    }
}
