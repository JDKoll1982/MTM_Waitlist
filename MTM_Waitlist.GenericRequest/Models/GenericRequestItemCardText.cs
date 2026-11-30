using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// The words the item step's family cards print, in the one place that decides them.
/// </summary>
/// <remarks>
/// Resolved through the resource mechanism with the approved wording as the fallback, so a missing entry shows the
/// words rather than a bare resource key — the same rule every other card label in this flow follows.
/// </remarks>
public static class GenericRequestItemCardText
{
    /// <summary>The heading on the card that stands for a category's inventoried goods.</summary>
    public static string InventoriedGoods => Resolve("GenericRequest_Item_Card_InventoriedGoods.Text", "Inventoried Goods");

    /// <summary>The smaller line above the system's name, e.g. <c>Inventoried with:</c>.</summary>
    public static string InventoriedWith => Resolve("GenericRequest_Item_Card_InventoriedWith.Text", "Inventoried with:");

    /// <summary>One resource's text, with the approved wording as the fallback.</summary>
    private static string Resolve(string key, string fallback)
    {
        var localized = key.GetLocalized();

        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
