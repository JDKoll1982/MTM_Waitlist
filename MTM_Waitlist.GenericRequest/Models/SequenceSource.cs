namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>Which system supplied a part row, or a sequence, to the part step.</summary>
/// <remarks>
/// The three values are also the fixed order the sources are listed in, so a sequence two systems agree on
/// always reads the same way (plan OD-5).
/// </remarks>
public enum SequenceSource
{
    /// <summary>The part is the work order's own part in Infor Visual.</summary>
    VisualOwnPart,

    /// <summary>The part appears as a requirement at an operation in Infor Visual.</summary>
    VisualRequirement,

    /// <summary>The WIP floor holds the part at that operation.</summary>
    WipFloor,
}
