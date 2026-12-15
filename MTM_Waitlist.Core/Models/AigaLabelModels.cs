namespace MTM_Waitlist.Module_Core.Models;

/// <summary>Which AIGA production label format is printed for a part's connected operation.</summary>
public enum AigaLabelKind
{
    None,

    /// <summary>The last available sequence for the part, unless its next resource is OUTSIDE_SERVICE: <c>MTAIGARPT1</c>.</summary>
    FinishedPart,

    /// <summary>Work in process, or outside service even on the last sequence: <c>MTAIGARPT2</c> with any next step.</summary>
    InProcessPart,
}

/// <summary>Why no label can be printed for the reviewed pickup.</summary>
public enum AigaLabelUnavailableReason
{
    None,
    NoPart,
    NoConnectedOperation,
    NoWorkOrder,
    ReadFailed,
}

/// <summary>The context a review page knows about its pickup when it asks for the label decision.</summary>
public sealed record AigaLabelContext(
    string PartNumber,
    string PartDescription = "",
    string WorkOrder = "",
    string Sequence = "",
    string EmployeeNumber = "");

/// <summary>The label decision and the values the print prompt starts with.</summary>
public sealed record AigaLabelResolution
{
    public bool IsAvailable { get; init; }

    public AigaLabelKind Kind { get; init; } = AigaLabelKind.None;

    public AigaLabelUnavailableReason UnavailableReason { get; init; } = AigaLabelUnavailableReason.None;

    public string PartNumber { get; init; } = string.Empty;

    public string PartDescription { get; init; } = string.Empty;

    public string WorkOrderType { get; init; } = string.Empty;

    public string WorkOrderBaseId { get; init; } = string.Empty;

    public string WorkOrderLotId { get; init; } = string.Empty;

    public string WorkOrderSplitId { get; init; } = string.Empty;

    public string WorkOrderSubId { get; init; } = string.Empty;

    public string Sequence { get; init; } = string.Empty;

    public string NextOperation { get; init; } = string.Empty;

    public string NextResourceId { get; init; } = string.Empty;

    public string EmployeeNumber { get; init; } = string.Empty;

    public bool IsFinishedPart => Kind == AigaLabelKind.FinishedPart;

    public bool IsInProcessPart => Kind == AigaLabelKind.InProcessPart;

    public bool HasNextOperation => !string.IsNullOrWhiteSpace(NextOperation);

    public bool HasNextResource => !string.IsNullOrWhiteSpace(NextResourceId);

    /// <summary>The form title printed in the green bar; matches the AIGA report templates.</summary>
    public string LabelTitle => IsInProcessPart
        ? "In Process Part Label"
        : IsFinishedPart ? "Finished Part Label" : string.Empty;

    /// <summary>The form revision printed at the bottom right.</summary>
    public string Revision => IsInProcessPart
        ? "QF860-1-11 REV B"
        : IsFinishedPart ? "QF860-1-10 REV B" : string.Empty;

    /// <summary>The work order as the label prints it, for example <c>WO-032516/1-0</c>.</summary>
    public string WorkOrderDisplay
    {
        get
        {
            if (string.IsNullOrWhiteSpace(WorkOrderBaseId))
            {
                return string.Empty;
            }

            var display = $"{WorkOrderBaseId}/{WorkOrderLotId}-{WorkOrderSplitId}";
            if (!string.IsNullOrWhiteSpace(WorkOrderSubId) && !string.Equals(WorkOrderSubId, "0", StringComparison.Ordinal))
            {
                display += $"-{WorkOrderSubId}";
            }

            return display;
        }
    }

    /// <summary>The operation sequence the work-order barcode carries: the next operation on a WIP tag when one exists.</summary>
    public string BarcodeSequence =>
        IsInProcessPart && HasNextOperation ? NextOperation : Sequence;

    /// <summary>The work-order barcode payload without the Code 39 start and stop stars.</summary>
    public string WorkOrderBarcodePayload =>
        $"%2{WorkOrderBaseId}${WorkOrderLotId}${WorkOrderSplitId}${WorkOrderSubId}${BarcodeSequence}%";

    /// <summary>The Code 39 text for the part barcode, including its start and stop stars.</summary>
    public string PartBarcodeText => $"*{PartNumber}*";

    /// <summary>The Code 39 text for the load quantity barcode.</summary>
    public static string LoadQtyBarcodeText(string loadQty) => $"*{loadQty}*";

    /// <summary>The Code 39 text for the work-order barcode.</summary>
    public string WorkOrderBarcodeText => $"*{WorkOrderBarcodePayload}*";
}

/// <summary>What the print prompt still needs from the operator.</summary>
public enum AigaLabelPromptError
{
    None,
    LoadQtyRequired,
    LoadQtyInvalid,
    EmployeeRequired,
}

/// <summary>Pure validation for the label prompt, kept out of the dialog so it is testable.</summary>
public static class AigaLabelPromptRules
{
    public static AigaLabelPromptError Validate(string? loadQty, string? employeeId, out int parsedLoadQty)
    {
        parsedLoadQty = 0;
        var qtyText = (loadQty ?? string.Empty).Trim();
        if (qtyText.Length == 0)
        {
            return AigaLabelPromptError.LoadQtyRequired;
        }

        if (!int.TryParse(qtyText, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out parsedLoadQty)
            || parsedLoadQty <= 0)
        {
            parsedLoadQty = 0;
            return AigaLabelPromptError.LoadQtyInvalid;
        }

        if (string.IsNullOrWhiteSpace(employeeId))
        {
            return AigaLabelPromptError.EmployeeRequired;
        }

        return AigaLabelPromptError.None;
    }
}
