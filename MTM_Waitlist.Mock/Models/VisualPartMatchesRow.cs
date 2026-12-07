namespace MTM_Waitlist.Mock.Models;

/// <summary>One result row of read shape 9, <c>part_matches</c>.</summary>
/// <remarks>
/// One row per part the term matches. The description travels with the number because that is what the person
/// reads when picking the part they meant, exactly as the live read answers it.
/// </remarks>
public sealed record VisualPartMatchesRow
{
    /// <summary>The part number.</summary>
    public string PartNumber { get; init; } = string.Empty;

    /// <summary>The part's description, or empty when the plant holds none.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// The plant's <c>PART.PRODUCT_CODE</c>: which business the part belongs to, or empty when it carries none.
    /// </summary>
    public string ProductCode { get; init; } = string.Empty;

    /// <summary>
    /// The plant's <c>PART.COMMODITY_CODE</c>: what the part physically is, or empty when it carries none.
    /// </summary>
    /// <remarks>
    /// Both codes travel so the part step can tell a coil or flatstock — stocked as whole pieces, at no sequence —
    /// from an inventoried part standing at an operation, using the plant's own classification instead of guessing
    /// from the number's prefix.
    /// </remarks>
    public string CommodityCode { get; init; } = string.Empty;

    /// <summary>
    /// The part's stock summed over every location, so the card states what is on hand beside the number.
    /// </summary>
    /// <remarks>
    /// The same figure read shape 7 answers for one part, computed by the same read that finds the matches. A part
    /// the plant knows but stocks nowhere answers zero, which is a real answer and not a missing one.
    /// </remarks>
    public decimal WarehouseQuantity { get; init; }
}
