namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// The Fluent glyph each part row draws, in the one place that decides it.
/// </summary>
/// <remarks>
/// <para>
/// A row is still chosen by reading it, so the glyph is a scan aid and never the only difference between two rows:
/// the part number and the secondary line stay the contract. That is why an unrecognised row falls back to the
/// component glyph rather than drawing nothing, which would leave one row looking unlike its neighbours.
/// </para>
/// <para>
/// The floor's rows are told apart by what the operation itself is called — a welder is not a press — and a part
/// card by whether its number or description names a blank or a patch. Those words are the only thing a part-level
/// row carries that tells flat stock from a formed component; the plant's classification codes are not on the card.
/// </para>
/// </remarks>
public static class GenericRequestPartGlyphs
{
    /// <summary>A component: a formed part such as a bracket.</summary>
    public const string Component = "\uE950";

    /// <summary>A page: flat stock — a blank or a weld patch.</summary>
    public const string Sheet = "\uE7C3";

    /// <summary>A device: the press or work centre an operation runs at.</summary>
    public const string Machine = "\uE772";

    /// <summary>A robot: a robotic welder, which is a different machine from a press.</summary>
    public const string Robot = "\uE99A";

    /// <summary>The glyph a row draws for the part it names.</summary>
    /// <param name="part">The row, with the operation and description the supplying system answered.</param>
    public static string For(GenericRequestPartOption part)
    {
        ArgumentNullException.ThrowIfNull(part);

        return part.HasOperation
            ? Mentions(part.Description, "weld") ? Robot : Machine
            : Mentions(part.PartNumber, "blank") || Mentions(part.PartNumber, "patch")
                || Mentions(part.Description, "blank") || Mentions(part.Description, "patch")
                ? Sheet
                : Component;
    }

    /// <summary>Whether a row's own text names the word, in any casing the supplying system wrote it in.</summary>
    private static bool Mentions(string text, string word) =>
        text.Length > 0 && text.Contains(word, StringComparison.OrdinalIgnoreCase);
}
