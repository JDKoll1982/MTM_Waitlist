using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Module_Waitlist.Models;

/// <summary>
/// The Fluent glyph each Category card draws on the New Request Category step, in the one place that decides it.
/// </summary>
/// <remarks>
/// <para>
/// The generic flow's choice cards put a glyph beside every name, and this step is the same kind of screen, so it
/// draws the same way rather than restating the card's look. The glyph is a scan aid, never the only difference
/// between two cards: the name and the option count stay the contract.
/// </para>
/// <para>
/// The mapping reads what the Category means — goods being collected, a delivery being sent, help being asked for,
/// something written in the requester's own words — so a card never draws nothing and the four never look alike.
/// </para>
/// </remarks>
public static class NewRequestCategoryGlyphs
{
    /// <summary>A parcel: goods picked up from another location.</summary>
    public const string Goods = "\uE7B8";

    /// <summary>A paper plane: something sent to this work center.</summary>
    public const string Send = "\uE724";

    /// <summary>A question mark: help with a thing.</summary>
    public const string Help = "\uE897";

    /// <summary>A pencil: a request described in the requester's own words.</summary>
    public const string Written = "\uE70F";

    /// <summary>The glyph a Category card draws for its Category.</summary>
    /// <param name="category">The Category the card stands for.</param>
    public static string For(RequestCategory category) => category switch
    {
        RequestCategory.Pickup => Goods,
        RequestCategory.Deliver => Send,
        RequestCategory.Assist => Help,
        _ => Written,
    };
}
