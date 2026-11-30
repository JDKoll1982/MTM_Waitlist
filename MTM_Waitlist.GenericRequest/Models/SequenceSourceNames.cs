using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>The name a person reads for each source, in the one place that decides it.</summary>
public static class SequenceSourceNames
{
    /// <summary>The source's name, localized.</summary>
    public static string Of(SequenceSource source) => source switch
    {
        SequenceSource.VisualOwnPart => "GenericRequest_Part_Source_VisualOwnPart.Text".GetLocalized(),
        SequenceSource.VisualRequirement => "GenericRequest_Part_Source_VisualRequirement.Text".GetLocalized(),
        SequenceSource.WipFloor => "GenericRequest_Part_Source_WipFloor.Text".GetLocalized(),
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, "That source has no name."),
    };

    /// <summary>
    /// The system a source is inventoried in, which is what a sequence card names.
    /// </summary>
    /// <remarks>
    /// Both Infor Visual sources are one system: a person reading the card wants to know which system holds the part,
    /// not whether Visual recorded it as the order's own part or as a requirement at an operation.
    /// </remarks>
    public static string SystemOf(SequenceSource source) => source switch
    {
        SequenceSource.VisualOwnPart or SequenceSource.VisualRequirement =>
            "GenericRequest_Part_System_Visual.Text".GetLocalized(),
        SequenceSource.WipFloor => "GenericRequest_Part_System_Wip.Text".GetLocalized(),
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, "That source has no system."),
    };
}
