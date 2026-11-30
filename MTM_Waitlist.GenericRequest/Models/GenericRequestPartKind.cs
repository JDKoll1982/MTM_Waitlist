using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// Which catalogue item a stated part becomes, and which parts an item that already names one may state.
/// </summary>
/// <remarks>
/// <para>
/// <b>The part number decides the item, not the card.</b> The item step offers the category's inventoried goods as two
/// cards — one per plant system — rather than one card per material kind, because a person on the floor knows the
/// number they are collecting and not which catalogue item the plant files it under. Once the number is stated, the
/// kind of part it names is read from the plant's own classification (<c>waitlist_part_classifications</c>) and this
/// type answers the catalogue item that kind belongs to.
/// </para>
/// <para>
/// <b>Pickup states one coil-or-flatstock item; Deliver names the two separately.</b> That is the catalogue's own
/// shape: <c>pickup-coil</c> is the merged Pickup item that delivers either material, while Deliver carries
/// <c>deliver-coil</c> and <c>deliver-flatstock</c> side by side. Anything that is neither a coil nor a flatstock is a
/// component, which both categories carry.
/// </para>
/// <para>
/// <b>The gate stays for the items that still name one thing.</b> A wrong-coil replacement, a die, a dunnage part and
/// the rest keep their own cards and their own rules, so a coil number typed against a die request is still refused.
/// A card that names no item yet — the inventoried-goods card — accepts any proved number, because the number is what
/// decides what the request is.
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
    /// The catalogue item a part of <paramref name="partType"/> becomes in <paramref name="category"/>, or null when
    /// the category has no item for that kind.
    /// </summary>
    /// <param name="category">The umbrella category the request was raised under, e.g. <c>Pickup</c>.</param>
    /// <param name="partType">What kind of part the plant says the stated number is.</param>
    public static string? ItemCodeFor(string? category, RequestPartType partType)
    {
        var name = (category ?? string.Empty).Trim();
        var isCoilOrFlatstock = partType is RequestPartType.Coil or RequestPartType.Flatstock;

        if (string.Equals(name, RequestCategory.Pickup.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            // Pickup's one material item covers both materials, which is exactly what a request raised from the
            // inventoried-goods card is about.
            return isCoilOrFlatstock ? "pickup-coil" : "pickup-component";
        }

        if (string.Equals(name, RequestCategory.Deliver.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return partType switch
            {
                RequestPartType.Coil => "deliver-coil",
                RequestPartType.Flatstock => "deliver-flatstock",
                _ => "deliver-component",
            };
        }

        return null;
    }

    /// <summary>
    /// Whether the chosen Item's requester may state a part of this kind. An item that names no item of its own yet —
    /// the inventoried-goods card — accepts anything, because the number is what decides what the request is; every
    /// other item keeps its own rule, so a coil is still refused against a die or dunnage request.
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
