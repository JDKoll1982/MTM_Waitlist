namespace MTM_Waitlist.Module_Settings.Models;

/// <summary>
/// Which of Infor Visual's two classification columns a code is read from.
/// </summary>
/// <remarks>
/// They are different vocabularies that answer different questions, so a code is only ever looked up in its own
/// column: <c>PRODUCT_CODE</c> says which business a part belongs to, <c>COMMODITY_CODE</c> says what it physically
/// is. The names match <c>waitlist_part_classifications.code_kind</c> exactly.
/// </remarks>
public enum PartCodeKind
{
    /// <summary><c>PART.PRODUCT_CODE</c> — the business the part belongs to.</summary>
    Product,

    /// <summary><c>PART.COMMODITY_CODE</c> — what the part physically is.</summary>
    Commodity,
}
