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

    /// <summary>A shape card's title, e.g. <c>Thing at this work centre</c>.</summary>
    /// <param name="definition">The shape the card stands for.</param>
    public static string ShapeTitle(GenericRequestItemShapeDefinition definition) =>
        Resolve(definition.TitleKey, definition.Title);

    /// <summary>A shape card's one-line caption, e.g. <c>riser table, hopper</c>.</summary>
    /// <param name="definition">The shape the card stands for.</param>
    public static string ShapeCaption(GenericRequestItemShapeDefinition definition) =>
        Resolve(definition.CaptionKey, definition.Caption);

    /// <summary>The thing card's question, asked on the item step because its answer decides the stored code.</summary>
    public static string ThingPrompt => Resolve("GenericRequest_Item_Card_Thing_Prompt.Text", "Which thing?");

    /// <summary>One of the thing card's answers, e.g. <c>Riser table</c>.</summary>
    /// <param name="choice">The answer.</param>
    public static string ThingChoiceLabel(GenericRequestThingChoice choice) =>
        Resolve(choice.LabelKey, choice.Label);

    /// <summary>One resource's text, with the approved wording as the fallback.</summary>
    private static string Resolve(string key, string fallback)
    {
        var localized = key.GetLocalized();

        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
