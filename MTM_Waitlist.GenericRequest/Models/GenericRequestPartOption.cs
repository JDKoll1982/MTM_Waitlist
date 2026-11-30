namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// A part the requester can state, with the system that supplied it.
/// </summary>
/// <param name="PartNumber">The accepted number.</param>
/// <param name="Description">Its description, or empty when the supplying system holds none.</param>
/// <param name="Source">The system that supplied this row.</param>
/// <param name="ProductCode">
/// The plant's <c>PRODUCT_CODE</c> for the part, or empty when it carries none or the system that supplied it does
/// not classify parts. This and <paramref name="CommodityCode"/> are what the part kind is read from.
/// </param>
/// <param name="CommodityCode">
/// The plant's <c>COMMODITY_CODE</c> for the part, or empty when it carries none or the supplying system does not
/// classify parts.
/// </param>
/// <remarks>
/// The quantity on hand is deliberately absent: a quantity belongs to a chosen sequence, not to a part
/// (FR-007).
/// </remarks>
public sealed record GenericRequestPartOption(
    string PartNumber,
    string Description,
    SequenceSource Source,
    string ProductCode = "",
    string CommodityCode = "")
{
    /// <summary>The supplying system's name, ready to draw.</summary>
    public string SourceDisplay => SequenceSourceNames.Of(Source);

    /// <summary>
    /// Whether the supplying system classified the part at all. The WIP floor holds numbers without the plant's part
    /// master codes, so a floor row answers false and its kind is then unknown rather than guessed.
    /// </summary>
    public bool HasClassification => ProductCode.Length > 0 || CommodityCode.Length > 0;

    /// <summary>
    /// The part number, because a control that fills a text field from an item falls back to this when nothing
    /// declares a display member. A text box showing a record's own shape is a display bug, not information.
    /// </summary>
    public override string ToString() => PartNumber;
}
