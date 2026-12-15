using MTM_Waitlist.Module_Core.Models;

namespace MTM_Waitlist.Module_Core.Helpers;

/// <summary>Plain-language label card messages shared by the generic and work-center review pages.</summary>
public static class AigaLabelPresentation
{
    public static string CheckingMessage =>
        "AigaLabel_Status_Checking".GetLocalizedOrDefault("Checking the connected operation in Visual...");

    public static string ReadyMessage(AigaLabelResolution resolution)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        if (!resolution.IsInProcessPart)
        {
            return string.Format(
                culture,
                "AigaLabel_Status_Finished".GetLocalizedOrDefault("Work order {0} · Operation {1}"),
                resolution.WorkOrderDisplay,
                resolution.Sequence);
        }

        var parts = new List<string>
        {
            string.Format(
                culture,
                "AigaLabel_Status_Operation".GetLocalizedOrDefault("Work order {0} · Operation {1}"),
                resolution.WorkOrderDisplay,
                resolution.Sequence),
        };

        if (resolution.HasNextOperation)
        {
            parts.Add(string.Format(
                culture,
                "AigaLabel_Status_NextOperation".GetLocalizedOrDefault("Next operation {0}"),
                resolution.NextOperation));
        }

        if (resolution.HasNextResource)
        {
            parts.Add(string.Format(
                culture,
                "AigaLabel_Status_NextResource".GetLocalizedOrDefault("Next resource {0}"),
                resolution.NextResourceId));
        }

        return string.Join(" · ", parts);
    }

    public static string UnavailableMessage(AigaLabelUnavailableReason reason) => reason switch
    {
        AigaLabelUnavailableReason.NoPart =>
            "AigaLabel_Status_NoPart".GetLocalizedOrDefault("This request has no part number to label."),
        AigaLabelUnavailableReason.NoConnectedOperation =>
            "AigaLabel_Status_NoOperation".GetLocalizedOrDefault("No connected operation was found for this part in Visual."),
        AigaLabelUnavailableReason.NoWorkOrder =>
            "AigaLabel_Status_NoWorkOrder".GetLocalizedOrDefault("No connected work order was found for this operation."),
        _ =>
            "AigaLabel_Status_ReadFailed".GetLocalizedOrDefault("The connected operation could not be read from Visual."),
    };

    public static string ValidationMessage(AigaLabelPromptError error) => error switch
    {
        AigaLabelPromptError.LoadQtyRequired =>
            "AigaLabel_Prompt_LoadQtyRequired".GetLocalizedOrDefault("Enter a load quantity."),
        AigaLabelPromptError.LoadQtyInvalid =>
            "AigaLabel_Prompt_LoadQtyInvalid".GetLocalizedOrDefault("Load quantity must be a whole number greater than zero."),
        AigaLabelPromptError.EmployeeRequired =>
            "AigaLabel_Prompt_EmployeeRequired".GetLocalizedOrDefault("Enter an employee ID."),
        _ => string.Empty,
    };

    public static string Text(string key, string fallback) => key.GetLocalizedOrDefault(fallback);
}
