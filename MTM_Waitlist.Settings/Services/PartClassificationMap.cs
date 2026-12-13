using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Module_Settings.Services;

/// <summary>
/// The plant's classification codes, read once and answered from memory: what kind of part a code names, and the
/// words a person reads for it.
/// </summary>
/// <remarks>
/// <para>
/// <b>The mapping is data, not code.</b> Infor Visual already classifies every part twice — <c>PRODUCT_CODE</c> says
/// which business the part belongs to, <c>COMMODITY_CODE</c> says what it physically is — and neither column carries
/// words a person can read (measured live 2026-12-01: <c>COMMODITY.DESCRIPTION</c> is empty for all 18 codes). The
/// conversion therefore lives in <c>waitlist_part_classifications</c>, is read through
/// <c>sp_waitlist_part_classifications_get</c>, and arrives here as rows. Nothing in the application guesses a part
/// kind from a part number's <c>MMC</c>/<c>MMF</c> prefix any more: that guess misreads the plant's own master, where
/// <c>MMC</c> also holds flatstock parts and <c>MMF</c> holds coils.
/// </para>
/// <para>
/// <b>This type still reads two statements, and both come from the plant's own data, not from a guess.</b> An
/// <c>EXP_*</c> product code outranks the commodity, because a packaging expense is an expense whatever material it
/// is made of. And customer-supplied material (<c>M Matl Cust Sup</c>) is the one family whose code says only that
/// the customer supplied it, so the number's <c>MMCCS</c>/<c>MMFCS</c>/<c>MMRCS</c> suffix and the description's
/// first material word separate coil from flatstock from bar — the rule the plant itself uses for those part numbers.
/// </para>
/// <para>
/// <see cref="BuiltIn"/> is what the application answers with before the read has happened, or when the store cannot
/// be asked. It is the same set of rows the seed ships, and <c>PartClassificationMapTests</c> fails if the two ever
/// disagree, so the fallback can never drift into a different answer than the table.
/// </para>
/// </remarks>
public sealed class PartClassificationMap
{
    /// <summary>The customer-supplied commodity code, whose kind the part number and description have to name.</summary>
    public const string CustomerSuppliedCode = "M Matl Cust Sup";

    /// <summary>The product-code family that names an expense whatever the commodity says.</summary>
    public const string ExpenseProductPrefix = "EXP_";

    /// <summary>The tooling product code, which names tooling when the commodity names nothing.</summary>
    public const string ToolingProductCode = "MFG_TOOLING";

    private readonly Dictionary<(PartCodeKind Kind, string Code), PartClassification> _byCode;
    private readonly IReadOnlyList<PartClassification> _rows;

    /// <summary>Builds the map from the rows a store read returned.</summary>
    /// <param name="rows">The classification rows, in the order the read returned them.</param>
    public PartClassificationMap(IEnumerable<PartClassification> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        _byCode = new Dictionary<(PartCodeKind Kind, string Code), PartClassification>();
        foreach (var row in rows)
        {
            // One row per code is the table's own guarantee; the first row wins rather than throwing, so a
            // duplicated code can never take a screen down.
            _byCode.TryAdd((row.Kind, NormalizeCode(row.Code)), row);
        }

        _rows = _byCode.Values.ToArray();
    }

    /// <summary>The rows this map was built from, ordered the way the read answered them.</summary>
    public IReadOnlyList<PartClassification> Rows => _rows;

    /// <summary>
    /// The rows the application ships with: the same set the seed writes, so a store that cannot be asked still
    /// answers exactly what it would have answered.
    /// </summary>
    public static PartClassificationMap BuiltIn { get; } = new(BuiltInRows());

    /// <summary>The kind a code names, or <see cref="RequestPartType.Unknown"/> when the code is unknown or names none.</summary>
    public RequestPartType TypeOf(PartCodeKind kind, string? code) =>
        _byCode.TryGetValue((kind, NormalizeCode(code)), out var row) ? row.PartType : RequestPartType.Unknown;

    /// <summary>
    /// The words a person reads for a code, or empty when the code is not one the plant classifies.
    /// </summary>
    public string DisplayNameFor(PartCodeKind kind, string? code) =>
        _byCode.TryGetValue((kind, NormalizeCode(code)), out var row) ? row.DisplayName : string.Empty;

    /// <summary>
    /// What kind of part these codes name, applying the plant's own precedence: an expense product code first, then
    /// the commodity, and the product code again when the commodity named nothing.
    /// </summary>
    /// <param name="productCode">Infor Visual <c>PART.PRODUCT_CODE</c>.</param>
    /// <param name="commodityCode">Infor Visual <c>PART.COMMODITY_CODE</c>.</param>
    /// <param name="partNumber">The part number, whose suffix names a customer-supplied material's form.</param>
    /// <param name="description">The description, whose first material word breaks a customer-supplied tie.</param>
    public RequestPartType Classify(
        string? productCode,
        string? commodityCode,
        string? partNumber = null,
        string? description = null)
    {
        var product = NormalizeCode(productCode);
        var productType = TypeOf(PartCodeKind.Product, product);

        if (productType == RequestPartType.Expense
            || product.StartsWith(ExpenseProductPrefix, StringComparison.Ordinal))
        {
            return RequestPartType.Expense;
        }

        var commodityType = TypeOf(PartCodeKind.Commodity, commodityCode);

        if (commodityType == RequestPartType.CustomerSupplied)
        {
            return ClassifyCustomerSupplied(partNumber, description);
        }

        return commodityType != RequestPartType.Unknown ? commodityType : productType;
    }

    /// <summary>
    /// Whether these codes name a coil or a flatstock — the two kinds stocked as whole pieces and attributed to no
    /// work-order sequence.
    /// </summary>
    public bool IsCoilOrFlatstock(string? productCode, string? commodityCode, string? partNumber = null, string? description = null) =>
        Classify(productCode, commodityCode, partNumber, description) is RequestPartType.Coil or RequestPartType.Flatstock;

    /// <summary>
    /// What kind of customer-supplied material a part is: the commodity says only that the customer supplied it, so
    /// the part number's <c>MMC</c>/<c>MMF</c>/<c>MMR</c> prefix decides first and the description's material word
    /// otherwise.
    /// </summary>
    private static RequestPartType ClassifyCustomerSupplied(string? partNumber, string? description)
    {
        var normalizedPart = NormalizeCode(partNumber);

        if (normalizedPart.StartsWith("MMC", StringComparison.Ordinal))
        {
            return RequestPartType.Coil;
        }

        if (normalizedPart.StartsWith("MMF", StringComparison.Ordinal))
        {
            return RequestPartType.Flatstock;
        }

        if (normalizedPart.StartsWith("MMR", StringComparison.Ordinal))
        {
            return RequestPartType.BarRound;
        }

        var normalizedDescription = NormalizeCode(description);

        if (ContainsWord(normalizedDescription, "COIL"))
        {
            return RequestPartType.Coil;
        }

        if (ContainsWord(normalizedDescription, "FLAT")
            || ContainsWord(normalizedDescription, "SHEET")
            || ContainsWord(normalizedDescription, "STRIP"))
        {
            return RequestPartType.Flatstock;
        }

        if (ContainsWord(normalizedDescription, "ROUND")
            || ContainsWord(normalizedDescription, "BAR")
            || ContainsWord(normalizedDescription, "ROD"))
        {
            return RequestPartType.BarRound;
        }

        return RequestPartType.CustomerSupplied;
    }

    /// <summary>
    /// The upper-cased, trimmed code with runs of spaces collapsed, because the plant's codes carry spaces
    /// (<c>M Matl Coil</c>) and a stray double space must not miss the row.
    /// </summary>
    private static string NormalizeCode(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : string.Join(' ', value.Trim().ToUpperInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Whether a normalized description carries a word. The description's punctuation is turned into spaces first, so
    /// "Coil, .018 X 24.203" and "COIL-12" both answer yes and "COILER" does not.
    /// </summary>
    private static bool ContainsWord(string description, string word)
    {
        if (description.Length == 0)
        {
            return false;
        }

        var words = description.Split(
            [' ', ',', '.', '/', '\\', '-', '"', '\'', '(', ')', '#', '*', ':', ';', '+', '&'],
            StringSplitOptions.RemoveEmptyEntries);

        return words.Any(candidate => string.Equals(candidate, word, StringComparison.Ordinal));
    }

    /// <summary>
    /// The codes the application ships with: the same 29 rows the seed writes, and the reason a store that cannot be
    /// asked still answers exactly what it would have answered.
    /// </summary>
    private static List<PartClassification> BuiltInRows() =>
    [
        new(PartCodeKind.Commodity, "M Matl Coil", "Coil stock", RequestPartType.Coil),
        new(PartCodeKind.Commodity, "S Matl Coil", "Customer coil stock", RequestPartType.Coil),
        new(PartCodeKind.Commodity, "M Matl Flat", "Flatstock", RequestPartType.Flatstock),
        new(PartCodeKind.Commodity, "M Matl Round", "Bar and round stock", RequestPartType.BarRound),
        new(PartCodeKind.Commodity, "M Matl Net-Shap", "Net-shape material", RequestPartType.RawOther),
        new(PartCodeKind.Commodity, "S Matl Net-Shap", "Customer net-shape material", RequestPartType.RawOther),
        new(PartCodeKind.Commodity, "M Matl Misc", "Other raw material", RequestPartType.RawOther),
        new(PartCodeKind.Commodity, CustomerSuppliedCode, "Customer-supplied material", RequestPartType.CustomerSupplied),
        new(PartCodeKind.Commodity, "M Fast Fastener", "Fasteners and hardware", RequestPartType.Hardware),
        new(PartCodeKind.Commodity, "E Stamped Item", "Stamped part", RequestPartType.StampedPart),
        new(PartCodeKind.Commodity, "E Assy Item", "Welded or assembled part", RequestPartType.Assembly),
        new(PartCodeKind.Commodity, "E Mach Item", "Machined part", RequestPartType.MachinedPart),
        new(PartCodeKind.Commodity, "T MFG Use Tools", "Tooling and fixtures", RequestPartType.Tooling),
        new(PartCodeKind.Commodity, "M Die Punch", "Die punch", RequestPartType.DieComponent),
        new(PartCodeKind.Commodity, "E Tooling", "Die-shop tooling", RequestPartType.DieComponent),
        new(PartCodeKind.Commodity, "E Trim Tooling", "Trim tooling", RequestPartType.DieComponent),
        new(PartCodeKind.Commodity, "E Fixture Item", "Fixture", RequestPartType.Tooling),
        new(PartCodeKind.Commodity, "E Repair Item", "Repair item", RequestPartType.Tooling),
        new(PartCodeKind.Commodity, string.Empty, "No commodity code", RequestPartType.Unknown),
        new(PartCodeKind.Product, "RM_PRESS", "Press raw material", RequestPartType.Unknown),
        new(PartCodeKind.Product, "RM_DIE", "Die raw material", RequestPartType.Unknown),
        new(PartCodeKind.Product, "FG_PRESS", "Press-room finished goods", RequestPartType.Unknown),
        new(PartCodeKind.Product, "FG_DIE", "Die-shop finished goods", RequestPartType.Unknown),
        new(PartCodeKind.Product, ToolingProductCode, "Manufacturing tooling and fixtures", RequestPartType.Tooling),
        new(PartCodeKind.Product, "EXP_PKG", "Packaging expense", RequestPartType.Expense),
        new(PartCodeKind.Product, "EXP_COOLANT", "Coolant expense", RequestPartType.Expense),
        new(PartCodeKind.Product, "EXP_SUPPLIES", "Supplies expense", RequestPartType.Expense),
        new(PartCodeKind.Product, "EXP_TOOLING", "Tooling expense", RequestPartType.Expense),
        new(PartCodeKind.Product, string.Empty, "No product code", RequestPartType.Unknown),
    ];
}
