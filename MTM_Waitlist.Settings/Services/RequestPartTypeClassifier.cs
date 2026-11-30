using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Module_Settings.Services;

/// <summary>
/// Derives a <see cref="RequestPartType"/> from the plant's own Infor Visual classification of a part.
/// </summary>
/// <remarks>
/// <para>
/// <b>The classification is the plant's, converted by data.</b> <c>PRODUCT_CODE</c> says which business a part
/// belongs to and <c>COMMODITY_CODE</c> says what it physically is; neither carries words a person can read, so
/// <c>waitlist_part_classifications</c> holds the conversion and <see cref="PartClassificationMap"/> holds it in
/// memory. This type applies the one precedence rule that table cannot express on its own, and nothing else.
/// </para>
/// <para>
/// <b>Measured on the live install (VISUAL/MTMFG, 2026-10-23, 8,895 parts):</b> 50 parts describe themselves with a
/// fastener word but are stamped parts ("Bolt Retainer Assembly"), and 73 parts coded <c>M Fast Fastener</c> never
/// name a fastener ("Boss", "Plug, Pipe", "Insulator"). Letting the description win would misfile both groups, which
/// is why a description is consulted only for <b>customer-supplied</b> material — the one family whose commodity code
/// does not say what the material is (200 parts, of which 144 are coils and 34 flatstock).
/// </para>
/// <para>
/// <b>What a part number's own prefix is worth.</b> It is not a classification and is never used as one: on the live
/// install <c>MMC</c> also holds five flatstock parts and <c>MMF</c> eight coil parts, so a prefix reads the plant's
/// master wrong. The only place a prefix still decides is a customer-supplied part's suffix
/// (<c>MMCCS</c>, <c>MMCSR</c>, <c>MMFCS</c>, <c>MMFSR</c>), where the plant's own convention is the only signal there
/// is; that rule lives in <see cref="PartClassificationMap"/> beside the codes it belongs to.
/// </para>
/// </remarks>
public static class RequestPartTypeClassifier
{
    /// <summary>The codes and words the classifier reads for one part.</summary>
    /// <param name="ProductCode">Infor Visual <c>PART.PRODUCT_CODE</c>.</param>
    /// <param name="CommodityCode">Infor Visual <c>PART.COMMODITY_CODE</c>.</param>
    /// <param name="PartNumber">The part number, whose suffix names a customer-supplied material's form.</param>
    /// <param name="Description">The part description, whose words break a customer-supplied tie.</param>
    public readonly record struct PartTypeInput(
        string? ProductCode,
        string? CommodityCode,
        string? PartNumber,
        string? Description);

    /// <summary>
    /// Classifies one part against the mapping in force — the store's <c>waitlist_part_classifications</c> rows once
    /// they have been read — answering <see cref="RequestPartType.Unknown"/> when nothing named a kind.
    /// </summary>
    /// <param name="input">The codes and words read for the part.</param>
    /// <param name="map">The classification rows to read them against.</param>
    public static RequestPartType Classify(PartTypeInput input, PartClassificationMap map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return map.Classify(input.ProductCode, input.CommodityCode, input.PartNumber, input.Description);
    }

    /// <summary>
    /// Classifies one part against the rows the application ships with, for a caller that has no store read
    /// available. Those rows are the same set the seed writes, so the answer matches the store's.
    /// </summary>
    /// <param name="input">The codes and words read for the part.</param>
    public static RequestPartType Classify(PartTypeInput input) =>
        Classify(input, PartClassificationMap.BuiltIn);
}
