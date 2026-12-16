using System.Globalization;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;

namespace MTM_Waitlist.Module_Setup.Services;

/// <summary>
/// Fills the work order's own-part subordinate row (Category WIP) from the database that owns the part's stock at
/// the operation being set up, using the same Yellow-versus-Green rule the AIGA label prints by
/// (<see cref="PartProcessResolver"/>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Yellow — work in process or outside service.</b> The part's stock is the WIP floor's, read from
/// <c>mtm_wip_application_winforms.inv_inventory</c> through <see cref="WipFloorInventoryService"/>, never Infor
/// Visual. One holding location is named, more than one reads "Multiple" (the row keeps the count so the review
/// can link to the locations window), and none reads "Unassigned" with On Hand 0. The row also names the previous
/// production operation the part comes from (operation and sequence are the same thing at the plant).
/// </para>
/// <para>
/// <b>Green — finished goods.</b> The stock is Infor Visual's, so the row keeps the location and quantity the
/// subordinate-parts read already gave it, and names no operation: a finished part has no operation to show.
/// The two databases are never mixed.
/// </para>
/// <para>
/// A work order whose last operation is the OUTSIDE_SERVICE operation is Yellow at every sequence — the
/// classification read (<c>GetPartSequences</c>) reports the last operation's own OUTSIDE_SERVICE resource as its
/// next resource — so no finished-goods label or Infor Visual stock read applies to its part anywhere in the flow.
/// </para>
/// </remarks>
public sealed class SetupWorkOrderPartStockService : ISetupWorkOrderPartStockService
{
    private const string WorkInProcessCategory = "WIP";

    /// <summary>Sequence 5 is the die shop's Die Maintenance step, never the operation a part came from.</summary>
    private const int DieShopSequence = 5;

    private const decimal LowStockThreshold = 10m;

    private readonly IVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow> _partSequences;
    private readonly WipFloorInventoryService _wipFloorInventory;

    public SetupWorkOrderPartStockService(
        IVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow> partSequences,
        WipFloorInventoryService wipFloorInventory)
    {
        ArgumentNullException.ThrowIfNull(partSequences);
        ArgumentNullException.ThrowIfNull(wipFloorInventory);
        _partSequences = partSequences;
        _wipFloorInventory = wipFloorInventory;
    }

    /// <inheritdoc />
    public async Task ApplyWorkOrderPartStockAsync(
        string normalizedWorkOrder,
        string partNumber,
        string sequenceNumber,
        IReadOnlyList<SetupSubordinatePart> subordinateParts,
        CancellationToken cancellationToken = default)
    {
        if (subordinateParts is null || subordinateParts.Count == 0)
        {
            return;
        }

        var wipRows = subordinateParts
            .Where(part => part is not null && string.Equals(part.Category, WorkInProcessCategory, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (wipRows.Length == 0)
        {
            return;
        }

        var rows = await ReadPartSequencesAsync(partNumber, cancellationToken).ConfigureAwait(false);
        var process = PartProcessResolver.Resolve(ToCandidates(rows), sequenceNumber, normalizedWorkOrder);
        if (process == PartProcessKind.FinishedGoods)
        {
            // Green: the finished part's stock is Infor Visual's, which is what the read already put on the row.
            AppLog.Info("SetupWorkOrderPart", $"WIP row for part '{partNumber}' at sequence '{sequenceNumber}' is finished goods (Green); keeping the Infor Visual values and naming no operation.");
            return;
        }

        if (process != PartProcessKind.WorkInProcess && process != PartProcessKind.OutsideService)
        {
            AppLog.Info("SetupWorkOrderPart", $"WIP row for part '{partNumber}' at sequence '{sequenceNumber}': the routing gave no process state, so the read's own values are kept.");
            return;
        }

        var operation = ResolvePreviousOperation(rows, normalizedWorkOrder, sequenceNumber);
        var locations = await _wipFloorInventory.GetInventoryLocationsAsync(partNumber, cancellationToken).ConfigureAwait(false);
        foreach (var row in wipRows)
        {
            row.Operation = operation;
            ApplyWipLocations(row, locations);
        }

        AppLog.Info("SetupWorkOrderPart", $"WIP row for part '{partNumber}' at sequence '{sequenceNumber}': {process} (Yellow), operation '{operation}', {locations.Count(location => location.Quantity > 0m)} holding location(s), on hand {wipRows[0].OnHandQuantity.ToString("0.##", CultureInfo.InvariantCulture)}.");
    }

    private async Task<IReadOnlyList<VisualPartSequencesRow>> ReadPartSequencesAsync(string partNumber, CancellationToken cancellationToken)
    {
        var normalizedPart = (partNumber ?? string.Empty).Trim();
        if (normalizedPart.Length == 0)
        {
            return Array.Empty<VisualPartSequencesRow>();
        }

        try
        {
            var rows = await _partSequences
                .ReadAsync(new VisualPartSequencesRequest(normalizedPart), cancellationToken)
                .ConfigureAwait(false);
            return rows ?? Array.Empty<VisualPartSequencesRow>();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error("SetupWorkOrderPart", ex, $"The routing for part '{normalizedPart}' could not be read, so the WIP row keeps the read's own values.");
            return Array.Empty<VisualPartSequencesRow>();
        }
    }

    private static IReadOnlyList<AigaLabelSequenceCandidate> ToCandidates(IReadOnlyList<VisualPartSequencesRow> rows)
    {
        return rows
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
            .ToArray();
    }

    /// <summary>
    /// The previous production operation of the work order's own routing: the highest sequence below the selected
    /// one that is not the die shop's sequence 5. Empty when there is none.
    /// </summary>
    private static string ResolvePreviousOperation(
        IReadOnlyList<VisualPartSequencesRow> rows,
        string normalizedWorkOrder,
        string sequenceNumber)
    {
        if (!TryReadSequence(sequenceNumber, out var selected))
        {
            return string.Empty;
        }

        var workOrder = (normalizedWorkOrder ?? string.Empty).Trim();
        var previous = 0;
        foreach (var row in rows)
        {
            if (row is null || row.CancelledOnly != 0)
            {
                continue;
            }

            if (!string.Equals(row.WorkOrderBaseId?.Trim(), workOrder, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(row.SequenceSource?.Trim(), "OwnPart", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (TryReadSequence(row.Sequence, out var sequence)
                && sequence < selected
                && sequence != DieShopSequence
                && sequence > previous)
            {
                previous = sequence;
            }
        }

        return previous > 0 ? previous.ToString(CultureInfo.InvariantCulture) : string.Empty;
    }

    private static bool TryReadSequence(string? text, out int sequence)
    {
        var normalized = (text ?? string.Empty).Trim();
        if (normalized.Length == 0 || normalized.Any(character => character is < '0' or > '9'))
        {
            sequence = 0;
            return false;
        }

        return int.TryParse(normalized, NumberStyles.None, CultureInfo.InvariantCulture, out sequence);
    }

    /// <summary>
    /// Writes the WIP floor's locations onto the row: one location by name, more than one as a count the review
    /// draws as "Multiple", none as no location (which reads "Unassigned") with nothing on hand.
    /// </summary>
    private static void ApplyWipLocations(SetupSubordinatePart row, IReadOnlyList<WipLocationQuantity> locations)
    {
        var holding = (locations ?? Array.Empty<WipLocationQuantity>())
            .Where(location => location is not null && !string.IsNullOrWhiteSpace(location.Location) && location.Quantity > 0m)
            .ToArray();

        row.LocationCount = holding.Length;
        row.Location = holding.Length == 1 ? holding[0].Location.Trim() : string.Empty;
        row.OnHandQuantity = holding.Sum(location => location.Quantity);
        row.IsLowStock = row.OnHandQuantity > 0m && row.OnHandQuantity < LowStockThreshold;
    }
}
