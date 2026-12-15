namespace MTM_Waitlist.Module_Core.Services;

/// <summary>The production process state a part's selected sequence puts it in.</summary>
public enum PartProcessKind
{
    Unknown,
    FinishedGoods,
    WorkInProcess,
    OutsideService,
}

/// <summary>
/// The single rule both the work-order request flow and the AIGA label flow use to classify a part's process:
/// a next resource of OUTSIDE_SERVICE is outside service, even on the last sequence; otherwise the last available
/// sequence is finished goods; every other sequence is work in process. Outside service prints the in-process label.
/// Non-conforming stock never changes this rule.
/// </summary>
public static class PartProcessResolver
{
    public const string OutsideServiceResourceId = "OUTSIDE_SERVICE";

    public static PartProcessKind Classify(bool isLastOperation, string? nextResourceId)
    {
        if (IsOutsideService(nextResourceId))
        {
            return PartProcessKind.OutsideService;
        }

        return isLastOperation
            ? PartProcessKind.FinishedGoods
            : PartProcessKind.WorkInProcess;
    }

    public static bool IsOutsideService(string? nextResourceId)
    {
        var normalized = (nextResourceId ?? string.Empty).Trim().Replace('_', ' ');
        return string.Equals(normalized, "OUTSIDE SERVICE", StringComparison.OrdinalIgnoreCase);
    }

    public static PartProcessKind Resolve(
        IReadOnlyList<AigaLabelSequenceCandidate>? rows,
        string? sequence,
        string? workOrder = null)
    {
        var chosen = SelectRow(rows, sequence, workOrder);
        return chosen is null
            ? PartProcessKind.Unknown
            : Classify(chosen.IsLastOperation, chosen.NextResourceId);
    }

    public static AigaLabelSequenceCandidate? SelectRow(
        IReadOnlyList<AigaLabelSequenceCandidate>? rows,
        string? sequence,
        string? workOrder = null)
    {
        var usable = (rows ?? Array.Empty<AigaLabelSequenceCandidate>())
            .Where(row => row is not null && row.CancelledOnly == 0)
            .ToList();
        if (usable.Count == 0)
        {
            return null;
        }

        var contextSequence = Normalize(sequence);
        var contextWorkOrder = Normalize(workOrder);

        if (contextSequence.Length > 0)
        {
            var matchingSequence = usable.FirstOrDefault(row =>
                string.Equals(Normalize(row.Sequence), contextSequence, StringComparison.OrdinalIgnoreCase));
            if (matchingSequence is not null)
            {
                if (contextWorkOrder.Length == 0 || MatchesWorkOrder(matchingSequence, contextWorkOrder))
                {
                    return matchingSequence;
                }

                var matchingSequenceAndWorkOrder = usable.FirstOrDefault(row =>
                    string.Equals(Normalize(row.Sequence), contextSequence, StringComparison.OrdinalIgnoreCase)
                    && MatchesWorkOrder(row, contextWorkOrder));
                if (matchingSequenceAndWorkOrder is not null)
                {
                    return matchingSequenceAndWorkOrder;
                }

                return matchingSequence;
            }
        }

        if (contextWorkOrder.Length > 0)
        {
            var matchingWorkOrder = usable.FirstOrDefault(row => MatchesWorkOrder(row, contextWorkOrder));
            if (matchingWorkOrder is not null)
            {
                return matchingWorkOrder;
            }
        }

        return usable[0];
    }

    private static bool MatchesWorkOrder(AigaLabelSequenceCandidate row, string workOrder)
    {
        var baseId = Normalize(row.WorkOrderBaseId);
        if (baseId.Length == 0)
        {
            return false;
        }

        if (string.Equals(baseId, workOrder, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (workOrder.StartsWith(baseId + "/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(
            $"{baseId}/{Normalize(row.WorkOrderLotId)}-{Normalize(row.WorkOrderSplitId)}",
            workOrder,
            StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string? value) => (value ?? string.Empty).Trim();
}
