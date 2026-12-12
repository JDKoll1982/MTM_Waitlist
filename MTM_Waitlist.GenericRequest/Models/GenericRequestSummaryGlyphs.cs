namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// The Fluent glyph each review row draws, in the one place that decides it.
/// </summary>
/// <remarks>
/// A row is still read by its label, so the glyph is a scan aid: it tells a part number from a quantity from the
/// person's own written answer before the label is read, which is what makes a six-row review readable in one pass.
/// The names are the glyphs' own names in the Segoe Fluent Icons list, so a later change can be checked against it
/// rather than guessed at.
/// </remarks>
public static class GenericRequestSummaryGlyphs
{
    /// <summary>A building: the work center the request belongs to.</summary>
    public const string WorkCenter = "\uEC0B";

    /// <summary>A tag: the category the request was raised under.</summary>
    public const string Category = "\uE8EC";

    /// <summary>A package: the catalogue item the request is for.</summary>
    public const string Item = "\uE8B7";

    /// <summary>A component: the part number the request is about.</summary>
    public const string Part = "\uE950";

    /// <summary>A pencil: an answer the requester wrote themselves.</summary>
    public const string Answer = "\uE70F";

    /// <summary>Processing: the operation the part stands at.</summary>
    public const string Sequence = "\uE9F5";

    /// <summary>A package: the dunnage a part travels in.</summary>
    public const string Dunnage = "\uE8B7";

    /// <summary>A bin: the scrap being removed.</summary>
    public const string Scrap = "\uE74D";

    /// <summary>A wrench: the tooling the request is for.</summary>
    public const string Die = "\uE90F";

    /// <summary>A stopwatch: the time the item allots.</summary>
    public const string Estimate = "\uE916";

    /// <summary>A calculator: how many of the thing the request is for.</summary>
    public const string Quantity = "\uE8EF";

    /// <summary>A document: the description the request carries.</summary>
    public const string Description = "\uE8A5";
}
