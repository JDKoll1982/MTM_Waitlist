using MTM_Waitlist.Module_Core.Models;

namespace MTM_Waitlist.Module_Core.Services;

/// <summary>One operation row as the label decision sees it, independent of the Visual read model.</summary>
public sealed record AigaLabelSequenceCandidate
{
    public string Sequence { get; init; } = string.Empty;

    public string OperationStatus { get; init; } = string.Empty;

    public bool IsLastOperation { get; init; }

    public string NextSequence { get; init; } = string.Empty;

    public string NextResource { get; init; } = string.Empty;

    public string NextResourceId { get; init; } = string.Empty;

    public string WorkOrderType { get; init; } = string.Empty;

    public string WorkOrderBaseId { get; init; } = string.Empty;

    public string WorkOrderLotId { get; init; } = string.Empty;

    public string WorkOrderSplitId { get; init; } = string.Empty;

    public string WorkOrderSubId { get; init; } = string.Empty;

    public int CancelledOnly { get; init; }
}

/// <summary>Pure AIGA label selection and typing rule, shared by the live service and tests.</summary>
public static class AigaLabelResolver
{
    public static AigaLabelResolution Resolve(
        AigaLabelContext context,
        IReadOnlyList<AigaLabelSequenceCandidate>? rows,
        string? resolvedDescription = null,
        string? signedInEmployeeNumber = null)
    {
        context ??= new AigaLabelContext(string.Empty);
        var partNumber = Normalize(context.PartNumber);
        if (partNumber.Length == 0)
        {
            return Unavailable(partNumber, AigaLabelUnavailableReason.NoPart);
        }

        var chosen = PartProcessResolver.SelectRow(rows, context.Sequence, context.WorkOrder);
        if (chosen is null)
        {
            return Unavailable(partNumber, AigaLabelUnavailableReason.NoConnectedOperation);
        }

        var workOrderBase = Normalize(chosen.WorkOrderBaseId);
        if (workOrderBase.Length == 0)
        {
            return Unavailable(partNumber, AigaLabelUnavailableReason.NoWorkOrder);
        }

        var description = Normalize(context.PartDescription);
        if (description.Length == 0)
        {
            description = Normalize(resolvedDescription);
        }

        var employeeNumber = Normalize(context.EmployeeNumber);
        if (employeeNumber.Length == 0)
        {
            employeeNumber = Normalize(signedInEmployeeNumber);
        }

        // The same sequence rule the work-order flow uses: a sequence whose next resource is OUTSIDE_SERVICE is
        // outside service even when it is the last one; otherwise the last available sequence is finished goods,
        // and every other sequence is work in process. Work in process and outside service print the In Process
        // label, with their next resource named on it.
        var kind = PartProcessResolver.Classify(chosen.IsLastOperation, chosen.NextResourceId)
            == PartProcessKind.FinishedGoods
            ? AigaLabelKind.FinishedPart
            : AigaLabelKind.InProcessPart;

        return new AigaLabelResolution
        {
            IsAvailable = true,
            Kind = kind,
            UnavailableReason = AigaLabelUnavailableReason.None,
            PartNumber = partNumber,
            PartDescription = description,
            WorkOrderType = Normalize(chosen.WorkOrderType),
            WorkOrderBaseId = workOrderBase,
            WorkOrderLotId = Normalize(chosen.WorkOrderLotId),
            WorkOrderSplitId = Normalize(chosen.WorkOrderSplitId),
            WorkOrderSubId = Normalize(chosen.WorkOrderSubId),
            Sequence = Normalize(chosen.Sequence),
            NextOperation = kind == AigaLabelKind.FinishedPart ? string.Empty : Normalize(chosen.NextSequence),
            NextResourceId = kind == AigaLabelKind.FinishedPart ? string.Empty : Normalize(chosen.NextResourceId),
            EmployeeNumber = employeeNumber,
        };
    }

    private static AigaLabelResolution Unavailable(string partNumber, AigaLabelUnavailableReason reason) => new()
    {
        IsAvailable = false,
        Kind = AigaLabelKind.None,
        UnavailableReason = reason,
        PartNumber = partNumber,
    };

    private static string Normalize(string? value) => (value ?? string.Empty).Trim();
}
