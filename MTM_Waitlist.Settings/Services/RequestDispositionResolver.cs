using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;

namespace MTM_Waitlist.Module_Settings.Services;

/// <summary>
/// End-to-end FG / WIP / Outside Service resolution for a finished-product part on a work center's
/// active setup job. Reads Infor Visual disposition input through the shape-5 fallback - live first,
/// and the <c>mtm_mock</c> mirror only when the source is unreachable - plus the MTM WIP Application
/// floor snapshot, and feeds the pure <see cref="RequestDispositionClassifier"/>.
///
/// The floor lookup is optional and a failed Visual read is caught here, so the resolver degrades to
/// "classify from whatever snapshot we have" - never a crash. The non-trivial composition lives in
/// <see cref="RequestDispositionMapper"/> (pure + unit tested); this class is intentionally thin.
/// </summary>
public sealed class RequestDispositionResolver
{
    private readonly IVisualReadFallback<VisualDispositionInputRequest, VisualDispositionInputRow> _dispositionInputFallback;
    private readonly WipFloorInventoryService _wipFloorInventoryService;
    private readonly IPartClassificationProvider _partClassifications;

    /// <summary>Creates the resolver.</summary>
    /// <param name="dispositionInputFallback">Shape 5, disposition input.</param>
    /// <param name="wipFloorInventoryService">The floor/WIP half, which stays always live (FR-018).</param>
    /// <param name="partClassifications">The plant's part-classification codes, which name what kind a part is.</param>
    public RequestDispositionResolver(
        IVisualReadFallback<VisualDispositionInputRequest, VisualDispositionInputRow> dispositionInputFallback,
        WipFloorInventoryService wipFloorInventoryService,
        IPartClassificationProvider partClassifications)
    {
        ArgumentNullException.ThrowIfNull(dispositionInputFallback);
        ArgumentNullException.ThrowIfNull(wipFloorInventoryService);
        ArgumentNullException.ThrowIfNull(partClassifications);

        _dispositionInputFallback = dispositionInputFallback;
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
        var input = await GetDispositionInputAsync(workOrder, partNumber, workCenter, cancellationToken).ConfigureAwait(false);
        return RequestDispositionClassifier.Classify(input);
    }

    /// <summary>
    /// Resolves both answers the card needs from one read: the job's product <b>disposition</b> (FG / WIP /
    /// Outside Service / NCM) and the part's own <b>type</b> (coil, flatstock, hardware, stamped part, …).
    /// </summary>
    /// <remarks>
    /// One read, because the two answers come from the same Visual row and a second read would be a second chance
    /// to disagree with the first. The part type is read from the plant's own <c>PRODUCT_CODE</c> and
    /// <c>COMMODITY_CODE</c>; the disposition stays Visual's answer about the job rather than the part, and a job
    /// routed to the subcontracted resource reads as work in process with the outside-service pickup's own signal
    /// beside it (IT, 2026-11-04).
    /// </remarks>
    public async Task<RequestJobClassification> GetClassificationAsync(
        string? workOrder,
        string? partNumber,
        string? workCenter = null,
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

        return new RequestJobClassification(
            RequestDispositionClassifier.Classify(input),
            partType,
            input.IsOutsideServiceWork);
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
