namespace MTM_Waitlist.Module_Shared.Helpers;

/// <summary>
/// The Fluent glyph a request Item draws, in the one place both request flows decide it.
/// </summary>
/// <remarks>
/// <para>
/// The two flows offer the same Items under the same catalogue codes, so the same code has to draw the same glyph on
/// a work-order request and on a generic one. The mapping reads what the code means — a die is tooling, scrap is
/// waste, dunnage is packing — instead of matching the catalogue one item at a time, so an item added to a category
/// later still draws a sensible glyph without a code change here.
/// </para>
/// <para>
/// A card is still chosen by reading it, so the glyph is a scan aid and never the only difference between two cards:
/// the name and the caption stay the contract. That is also why an unrecognised code falls back to the goods glyph
/// rather than drawing nothing, which would leave one tile looking unlike its neighbours.
/// </para>
/// </remarks>
public static class ItemGlyphs
{
    /// <summary>A parcel: goods or a container being collected, and the items that stand for them.</summary>
    public const string Goods = "\uE7B8";

    /// <summary>A wrench: tooling such as a die.</summary>
    public const string Tooling = "\uE90F";

    /// <summary>A bin: offal and waste being removed.</summary>
    public const string Waste = "\uE74D";

    /// <summary>A package: the packing a part travels in, which is what a dunnage item stands for.</summary>
    public const string Packing = "\uE8B7";

    /// <summary>A pencil: an item that asks the requester to write the thing in their own words.</summary>
    public const string Written = "\uE70F";

    /// <summary>The glyph an item card draws for its catalogue code.</summary>
    /// <param name="code">The item's stable catalogue code, such as <c>pickup-die</c>.</param>
    public static string For(string? code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return Goods;
        }

        if (HasSegment(code, "scrap"))
        {
            return Waste;
        }

        if (HasSegment(code, "dunnage"))
        {
            return Packing;
        }

        if (HasSegment(code, "other"))
        {
            return Written;
        }

        return HasSegment(code, "die") ? Tooling : Goods;
    }

    /// <summary>
    /// Whether one hyphen-separated part of a code is the word, so <c>pickup-die</c> matches and a code that happens
    /// to contain the same letters inside another word does not.
    /// </summary>
    private static bool HasSegment(string code, string segment)
    {
        foreach (var part in code.Split('-'))
        {
            if (string.Equals(part, segment, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
