using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// Which catalogue item a stated part becomes, and which parts an item that already names one may state.
/// </summary>
/// <remarks>
/// <para>
/// <b>The part number decides the item, not the card.</b> The item step offers one part card rather than one card per
/// material kind, because a person on the floor knows the number they are collecting and not which catalogue item the
/// plant files it under. Once the number is stated, the kind of part it names is read from the plant's own
/// classification (<c>waitlist_part_classifications</c>) and this type answers the catalogue item that kind belongs to.
/// </para>
/// <para>
/// <b>Pickup states one coil-or-flatstock item; Deliver names the two separately.</b> That is the catalogue's own
/// shape: <c>pickup-coil</c> is the merged Pickup item that delivers either material, while Deliver carries
/// <c>deliver-coil</c> and <c>deliver-flatstock</c> side by side. Anything that is neither a coil nor a flatstock is a
/// component, which both categories carry.
/// </para>
/// <para>
/// <b>The gate stays for the items that still name one thing.</b> A wrong-coil replacement, a die, a dunnage part and
/// the rest keep their own rules, so a coil number typed against a die request is still refused. The part card, which
/// names no material of its own, accepts any proved number — the number is what decides which item the request is —
/// and a product stated there lands on the same product item the thing card's route would have chosen.
/// </para>
/// </remarks>
public static class GenericRequestPartKind
{
    /// <summary>
    /// The catalogue items the item step folds into the inventoried-goods cards: the material items of Pickup and
    /// Deliver, each of which one of those cards replaces.
    /// </summary>
    private static readonly string[] s_inventoriedItemCodes =
    [
        "pickup-coil",
        "pickup-component",
        "deliver-coil",
        "deliver-flatstock",
        "deliver-component",
    ];

    /// <summary>
    /// The catalogue items that ask for a coil or a flatstock, and therefore the only items whose requester may state
    /// one.
    /// </summary>
    private static readonly string[] s_coilOrFlatstockItemCodes =
    [
        "pickup-coil",
        "deliver-coil",
        "deliver-flatstock",
        "deliver-wrong-coil",
        "deliver-wrong-flatstock",
    ];

    /// <summary>Whether this catalogue item is one the inventoried-goods cards stand for.</summary>
    public static bool IsInventoriedItem(string? itemCode)
    {
        var code = (itemCode ?? string.Empty).Trim();
        return s_inventoriedItemCodes.Any(candidate => string.Equals(candidate, code, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether the chosen Item asks for a coil or a flatstock.</summary>
    public static bool IsCoilOrFlatstockItem(string? itemCode)
    {
        var code = (itemCode ?? string.Empty).Trim();
        return s_coilOrFlatstockItemCodes.Any(candidate => string.Equals(candidate, code, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Whether the plant's classification calls the part a product the job makes, rather than material or tooling. Only
    /// a product has a state to state — a finished good, work in process, or work at a subcontractor — because only a
    /// product is something the plant makes and then moves.
    /// </summary>
    public static bool IsProductPart(RequestPartType partType) =>
        partType is RequestPartType.StampedPart or RequestPartType.Assembly or RequestPartType.MachinedPart;

    /// <summary>
    /// The catalogue item a part of <paramref name="partType"/> becomes in <paramref name="category"/>, or null when
    /// the category has no item for that kind.
    /// </summary>
    /// <param name="category">The umbrella category the request was raised under, e.g. <c>Pickup</c>.</param>
    /// <param name="partType">What kind of part the plant says the stated number is.</param>
    /// <param name="productState">
    /// Where the product is, when the part is the job's own product. It separates the three product pickups that used
    /// to be separate cards; a material or a component ignores it.
    /// </param>
    /// <param name="isNonConforming">
    /// Whether the stock sits at a non-conforming location. It outranks the product state for a pickup, because
    /// quarantined stock is never reported as finished goods or work in process.
    /// </param>
    /// <param name="isWrongMaterial">
    /// Whether the requester is bringing the material that should have been there rather than the one that was. Only
    /// Deliver has an item for it, and only for a material: a component has no wrong-material counterpart.
    /// </param>
    public static string? ItemCodeFor(
        string? category,
        RequestPartType partType,
        GenericRequestProductState productState = GenericRequestProductState.Unknown,
        bool isNonConforming = false,
        bool isWrongMaterial = false)
    {
        var name = (category ?? string.Empty).Trim();

        if (string.Equals(name, RequestCategory.Pickup.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return PickupItemCodeFor(partType, productState, isNonConforming);
        }

        if (string.Equals(name, RequestCategory.Deliver.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return DeliverItemCodeFor(partType, isWrongMaterial);
        }

        return null;
    }

    /// <summary>The Pickup item a part of <paramref name="partType"/> becomes.</summary>
    private static string PickupItemCodeFor(
        RequestPartType partType,
        GenericRequestProductState productState,
        bool isNonConforming)
    {
        if (isNonConforming)
        {
            return "pickup-ncm";
        }

        if (IsProductPart(partType))
        {
            return productState switch
            {
                GenericRequestProductState.InProcess => "pickup-wip",
                GenericRequestProductState.OutsideService => "pickup-outside-service",
                _ => "pickup-fg",
            };
        }

        // Pickup's one material item covers both materials, which is exactly what a request raised from the part
        // card is about.
        return partType is RequestPartType.Coil or RequestPartType.Flatstock ? "pickup-coil" : "pickup-component";
    }

    /// <summary>The Deliver item a part of <paramref name="partType"/> becomes.</summary>
    private static string DeliverItemCodeFor(RequestPartType partType, bool isWrongMaterial)
    {
        var isCoilOrFlatstock = partType is RequestPartType.Coil or RequestPartType.Flatstock;

        if (isWrongMaterial && isCoilOrFlatstock)
        {
            return partType == RequestPartType.Flatstock ? "deliver-wrong-flatstock" : "deliver-wrong-coil";
        }

        return partType switch
        {
            RequestPartType.Coil => "deliver-coil",
            RequestPartType.Flatstock => "deliver-flatstock",
            _ => "deliver-component",
        };
    }

    /// <summary>
    /// Whether the chosen card's requester may state a part of this kind. A card that names no item of its own yet —
    /// the part card — accepts any proved number, because the number is what decides what the request is; every other
    /// card keeps its own rule, so a coil is still refused against a die or dunnage request.
    /// </summary>
    /// <param name="itemCode">The catalogued item the request carries, or empty when the part decides it.</param>
    /// <param name="partType">What kind of part the plant says the stated number is.</param>
    public static bool AllowsPart(string? itemCode, RequestPartType partType)
    {
        if (string.IsNullOrWhiteSpace(itemCode))
        {
            return true;
        }

        return IsCoilOrFlatstockItem(itemCode) == (partType is RequestPartType.Coil or RequestPartType.Flatstock);
    }
}
