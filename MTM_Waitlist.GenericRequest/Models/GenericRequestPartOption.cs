using System.Globalization;

using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// A part the requester can state, with the system that supplied it.
/// </summary>/// <param name="PartNumber">The accepted number.</param>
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
/// <param name="Operation">
/// The operation the floor holds the part at, or empty when the supplying system is not the floor or its row names
/// no usable operation. A sequence and an operation are the same thing in this flow, so the card that carries one
/// states the sequence as well as the part.
/// </param>
/// <param name="QuantityOnHand">
/// The stock the supplying system holds for this row: Infor Visual's part-wide total for a part card, and the
/// floor's total for that part at that operation for a floor card. Zero is a real answer — the part is known and
/// holds none — and is drawn, not hidden.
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
    string CommodityCode = "",
    string Operation = "",
    decimal QuantityOnHand = 0m)
{
    /// <summary>The supplying system's name, ready to draw.</summary>
    public string SourceDisplay => SequenceSourceNames.Of(Source);

    /// <summary>
    /// The operation the floor holds this part at, or empty for a part-level card. A sequence and an operation are
    /// the same thing in this flow, so a card that names one is the part <em>and</em> the sequence the requester is
    /// stating.
    /// </summary>
    public bool HasOperation => Operation.Length > 0;

    /// <summary>The card's operation line, ready to draw, or empty when the card names no operation.</summary>
    public string OperationDisplay => HasOperation
        ? string.Format(
            CultureInfo.CurrentCulture,
            "GenericRequest_Part_Card_Operation.Text".GetLocalized(),
            Operation)
        : string.Empty;

    /// <summary>
    /// The card's on-hand line, ready to draw: the stock the supplying system holds, which is the part-wide total
    /// for Infor Visual and the part-at-that-operation total for the floor.
    /// </summary>
    public string QuantityDisplay => string.Format(
        CultureInfo.CurrentCulture,
        "GenericRequest_Part_Card_OnHand.Text".GetLocalized(),
        QuantityOnHand.ToString("0.##", CultureInfo.CurrentCulture));

    /// <summary>Whether the supplying system holds any of this part. Zero is a real answer, not a missing one.</summary>
    public bool HasStock => QuantityOnHand > 0m;

    /// <summary>
    /// The card's one secondary line: a floor card's operation and the operation's own name on one line, and a part
    /// card's description alone. One line rather than three is what keeps the row the height of a row.
    /// </summary>
    public string SecondaryDisplay => HasOperation
        ? Description.Length > 0
            ? OperationDisplay + " \u2022 " + Description
            : OperationDisplay
        : Description;

    /// <summary>Whether the card draws a secondary line at all.</summary>
    public bool HasSecondary => SecondaryDisplay.Length > 0;

    /// <summary>The glyph that says what kind of row this is, so a list of numbers can be scanned.</summary>
    public string Glyph => GenericRequestPartGlyphs.For(this);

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
