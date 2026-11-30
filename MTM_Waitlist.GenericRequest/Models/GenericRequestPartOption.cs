namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// A part the requester can state, with the system that supplied it.
/// </summary>
/// <param name="PartNumber">The accepted number.</param>
/// <param name="Description">Its description, or empty when the supplying system holds none.</param>
/// <param name="Source">The system that supplied this row.</param>
/// <remarks>
/// The quantity on hand is deliberately absent: a quantity belongs to a chosen sequence, not to a part
/// (FR-007).
/// </remarks>
public sealed record GenericRequestPartOption(string PartNumber, string Description, SequenceSource Source)
{
    /// <summary>The supplying system's name, ready to draw.</summary>
    public string SourceDisplay => SequenceSourceNames.Of(Source);

    /// <summary>
    /// The part number, because a control that fills a text field from an item falls back to this when nothing
    /// declares a display member. A text box showing a record's own shape is a display bug, not information.
    /// </summary>
    public override string ToString() => PartNumber;
}
