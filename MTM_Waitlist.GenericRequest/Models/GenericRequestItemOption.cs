using System.ComponentModel;

using MTM_Waitlist.Module_Shared.Helpers;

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
/// <remarks>
/// <b>A card is not always an item.</b> A shape card stands for a question rather than for one catalogue row, and
/// names no item of its own: what the requester states on the page behind it decides which stored item code the
/// request becomes. That is why <see cref="Code"/> can name a question rather than an item, and why only a card that
/// stands for exactly one row writes a code here.
/// </remarks>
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
    /// The smaller line above the card's detail, e.g. <c>Inventoried with:</c>, or empty for a card that carries a
    /// name alone.
    /// </summary>
    public string CardCaption { get; init; } = string.Empty;

    /// <summary>The card's third line, e.g. <c>VISUAL</c> or <c>WIP App</c>, or empty when it has none.</summary>
    public string CardDetail { get; init; } = string.Empty;

    /// <summary>
    /// Which plant system the request's part numbers are looked up in, or null for a card that is not about a part.
    /// </summary>
    public GenericRequestPartSystem? PartSystem { get; init; }

    /// <summary>Whether the card prints its smaller line.</summary>
    public bool HasCardCaption => CardCaption.Length > 0;

    /// <summary>Whether the card prints its third line.</summary>
    public bool HasCardDetail => CardDetail.Length > 0;

    /// <summary>
    /// Whether the card prints anything under its name — a subtitle, a system badge, or both — which is what decides
    /// whether the block beneath the title row is drawn at all.
    /// </summary>
    public bool HasCardMetadata => HasCardCaption || HasCardDetail;

    /// <summary>
    /// The Fluent glyph this card draws beside its name, so a goods card, a tooling card and a waste card can be told
    /// apart before the words are read.
    /// </summary>
    public string IconGlyph => ItemGlyphs.For(Code);

    /// <summary>Whether answering this item's question is required before the flow continues.</summary>
    public bool RequiresAnswer => AnswerKind != GenericRequestAnswerKind.None;

    /// <summary>
    /// The prefix every shape card's code carries, so a card that stands for a question can be told from a card that
    /// names a catalogue item.
    /// </summary>
    public const string ShapeCodePrefix = "shape-";

    /// <summary>
    /// Which of the six questions this card asks, or null for the older cards that name a catalogue item directly.
    /// </summary>
    public GenericRequestItemShape? Shape { get; init; }

    /// <summary>Whether this card asks one shape's question rather than naming one catalogue item.</summary>
    public bool IsShapeCard => Shape is not null;

    /// <summary>
    /// The card that asks one shape's question. It names no catalogue item: what the requester answers on the pages
    /// behind it decides which stored code the request records, which is why one card can stand for several codes.
    /// </summary>
    /// <param name="definition">The shape the card asks.</param>
    /// <param name="system">
    /// Which plant system the part card looks its number up in, or null for a card that is not about a part.
    /// </param>
    /// <param name="thingChoices">
    /// The answers the thing card offers on this category, or null for every other shape.
    /// </param>
    /// <param name="configuredItem">
    /// The configured catalogue row this shape stands for, when it stands for exactly one. A shape that resolves to a
    /// single stored code keeps that code's own question, so the words, the length limits and the allotment still come
    /// from the plant's configuration rather than from code here.
    /// </param>
    public static GenericRequestItemOption ForShape(
        GenericRequestItemShapeDefinition definition,
        GenericRequestPartSystem? system = null,
        GenericRequestThingChoice[]? thingChoices = null,
        GenericRequestItemOption? configuredItem = null)
    {
        var question = QuestionFor(definition.Shape, thingChoices, configuredItem);

        return new(
            Code: $"{ShapeCodePrefix}{definition.Shape.ToString().ToLowerInvariant()}",
            Name: GenericRequestItemCardText.ShapeTitle(definition),
            NeedsPart: definition.NeedsPart,
            NeedsDunnage: definition.NeedsDunnage,
            NeedsScrap: definition.NeedsScrap,
            NeedsDie: definition.NeedsDie,
            PromptText: question.Prompt,
            AnswerKind: question.Kind,
            AnswerOptions: question.Options,
            MinLength: question.MinLength,
            MaxLength: question.MaxLength,
            AllottedMinutes: question.Minutes)
        {
            CardCaption = GenericRequestItemCardText.ShapeCaption(definition),
            PartSystem = system,
            Shape = definition.Shape,
        };
    }

    /// <summary>
    /// The question a shape card asks on the item step. Only two shapes ask one there: the thing card, because its
    /// answer decides which stored code is recorded, and a card that stands for one configured item, which keeps that
    /// item's own question. A part, a die, a dunnage pair and a scrap type are asked by the page behind the card.
    /// </summary>
    private static (string Prompt, GenericRequestAnswerKind Kind, string[] Options, int MinLength, int MaxLength, int? Minutes) QuestionFor(
        GenericRequestItemShape shape,
        GenericRequestThingChoice[]? thingChoices,
        GenericRequestItemOption? configuredItem)
    {
        if (shape == GenericRequestItemShape.Thing && thingChoices is { Length: > 0 })
        {
            return (
                GenericRequestItemCardText.ThingPrompt,
                GenericRequestAnswerKind.Choice,
                [.. thingChoices.Select(GenericRequestItemCardText.ThingChoiceLabel)],
                0,
                0,
                null);
        }

        return configuredItem is null
            ? (string.Empty, GenericRequestAnswerKind.None, [], 0, 0, null)
            : (
                configuredItem.PromptText,
                configuredItem.AnswerKind,
                [.. configuredItem.AnswerOptions],
                configuredItem.MinLength,
                configuredItem.MaxLength,
                configuredItem.AllottedMinutes);
    }
}
