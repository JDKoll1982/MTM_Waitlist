namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// An item a category offers. The four flags say which extra steps this item's request needs, so the flow can skip a
/// page that does not apply instead of showing it empty. Every flag is read from the item's own declaration in the
/// catalogue, never from a list in code.
/// </summary>
/// <param name="Code">The item's stable catalogue code, which is what the store is written from.</param>
/// <param name="Name">The name a person reads.</param>
/// <param name="PromptText">
/// The question the item's configuration asks, or empty when it asks nothing. The requester answers it on the item
/// step, which is where the work-order flow asks the same question (FR-007).
/// </param>
/// <param name="AnswerKind">Whether the question takes free text, one of a fixed set, or nothing.</param>
/// <param name="AnswerOptions">The options a choice question offers, in the order the configuration lists them.</param>
/// <param name="MinLength">The shortest text answer the configuration accepts.</param>
/// <param name="MaxLength">The longest text answer the configuration accepts.</param>
/// <param name="AllottedMinutes">
/// The allotment configured for this item, or null when it configures none. Null is not zero: an item with no
/// configured time produces no estimate rather than a default (FR-013, FR-014).
/// </param>
public sealed record GenericRequestItemOption(
    string Code,
    string Name,
    bool NeedsPart,
    bool NeedsDunnage,
    bool NeedsScrap,
    bool NeedsDie,
    string PromptText,
    GenericRequestAnswerKind AnswerKind,
    IReadOnlyList<string> AnswerOptions,
    int MinLength,
    int MaxLength,
    int? AllottedMinutes)
{
    /// <summary>
    /// The code the one card that stands for every finished-product pickup carries. It is never written to a
    /// request: the page behind that card names the item that is.
    /// </summary>
    public const string FinishedProductGroupCode = "finished-product";

    /// <summary>Whether this card stands for every finished-product pickup rather than naming one item.</summary>
    public bool IsFinishedProductGroup => string.Equals(Code, FinishedProductGroupCode, StringComparison.Ordinal);

    /// <summary>Whether answering this item's question is required before the flow continues.</summary>
    public bool RequiresAnswer => AnswerKind != GenericRequestAnswerKind.None;

    /// <summary>
    /// The one card that stands for every finished-product pickup. Choosing it opens the page that asks which kind,
    /// so the card itself asks nothing and needs nothing.
    /// </summary>
    public static GenericRequestItemOption FinishedProductGroup(string name) => new(
        Code: FinishedProductGroupCode,
        Name: name,
        NeedsPart: false,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: false,
        PromptText: string.Empty,
        AnswerKind: GenericRequestAnswerKind.None,
        AnswerOptions: Array.Empty<string>(),
        MinLength: 0,
        MaxLength: 0,
        AllottedMinutes: null);
}
