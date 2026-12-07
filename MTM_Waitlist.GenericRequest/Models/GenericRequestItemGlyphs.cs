namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// The Fluent glyph each item card draws, in the one place that decides it.
/// </summary>
/// <remarks>
/// <para>
/// A card is still chosen by reading it, so the glyph is a scan aid and never the only difference between two cards:
/// the name and the system badge stay the contract. That is also why an unrecognised code falls back to the goods
/// glyph rather than drawing nothing, which would leave one tile looking unlike its neighbours.
/// </para>
/// <para>
/// The mapping reads what the code means — a die is tooling, scrap is waste — instead of matching the catalogue one
/// item at a time, so an item added to a category later still draws a sensible glyph without a code change here.
/// </para>
/// </remarks>
public static class GenericRequestItemGlyphs
{
    /// <summary>A parcel: goods or a container being collected, and the family cards that stand for them.</summary>
    public const string Goods = "\uE7B8";

    /// <summary>A wrench: tooling such as a die.</summary>
    public const string Tooling = "\uE90F";

    /// <summary>A bin: offal and waste being removed.</summary>
    public const string Waste = "\uE74D";

    /// <summary>A package: the packing a part travels in, which is what a dunnage card stands for.</summary>
    public const string Packing = "\uE8B7";

    /// <summary>A pencil: a card that asks the requester to write the thing in their own words.</summary>
    public const string Written = "\uE70F";

    /// <summary>The glyph an item card draws for its catalogue code.</summary>
    /// <param name="code">The item's stable catalogue code.</param>
    public static string For(string code)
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
