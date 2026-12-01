using System.ComponentModel;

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
/// <b>A card is not always an item.</b> Two of them stand for a family: the finished-product card stands for the four
/// catalogue pickups of one plant system and opens the page that asks which, and the inventoried-goods card stands
/// for the category's material items and names its item only once the part number says what kind of part it is.
/// Neither writes a code of its own to a request, which is why <see cref="Code"/> can name a group rather than an
/// item.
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
    int? AllottedMinutes) : INotifyPropertyChanged
{
    private bool _isSelected;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// The code the finished-product cards carry. It is never written to a request: the page behind the card names
    /// the item that is.
    /// </summary>
    public const string FinishedProductGroupCode = "finished-product";

    /// <summary>
    /// The code the inventoried-goods cards carry. It is never written to a request either: the part number the
    /// requester states decides which catalogue item the request becomes.
    /// </summary>
    public const string InventoriedGoodsGroupCode = "inventoried-goods";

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
    public string IconGlyph => GenericRequestItemGlyphs.For(Code);

    /// <summary>
    /// Whether this card is the one the requester chose, which is what draws its accent outline and its check.
    /// </summary>
    /// <remarks>
    /// The choice is held on the card rather than read from the grid's own selection so a reloaded step keeps drawing
    /// the same card as chosen, exactly as the category and work center cards do.
    /// </remarks>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    /// <summary>Whether this card stands for every finished-product pickup of one system rather than naming one item.</summary>
    public bool IsFinishedProductGroup =>
        Code.StartsWith(FinishedProductGroupCode, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether this card stands for the category's inventoried goods rather than naming one item.</summary>
    public bool IsInventoriedGoodsGroup =>
        Code.StartsWith(InventoriedGoodsGroupCode, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether this card names no item of its own, so the step behind it decides which one it is.</summary>
    public bool IsGroup => IsFinishedProductGroup || IsInventoriedGoodsGroup;

    /// <summary>Whether answering this item's question is required before the flow continues.</summary>
    public bool RequiresAnswer => AnswerKind != GenericRequestAnswerKind.None;

    /// <summary>
    /// The card that stands for every finished-product pickup of one system. Choosing it opens the page that asks
    /// which kind, so the card itself asks nothing and needs nothing.
    /// </summary>
    /// <param name="name">The name the card prints.</param>
    /// <param name="system">Which plant system the product's part numbers are looked up in.</param>
    /// <param name="caption">The card's smaller line, e.g. <c>Inventoried with:</c>.</param>
    /// <param name="detail">The card's third line, e.g. <c>VISUAL</c>.</param>
    public static GenericRequestItemOption FinishedProductGroup(
        string name,
        GenericRequestPartSystem system,
        string caption,
        string detail) => new(
        Code: $"{FinishedProductGroupCode}-{system.ToString().ToLowerInvariant()}",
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
        AllottedMinutes: null)
    {
        CardCaption = caption,
        CardDetail = detail,
        PartSystem = system,
    };

    /// <summary>
    /// The card that stands for a category's inventoried goods looked up in one system. It names no item: the part
    /// number decides whether the request is about a coil, a flatstock or a component, and the part step records the
    /// catalogue item that matches what the plant says the number is.
    /// </summary>
    /// <param name="name">The name the card prints.</param>
    /// <param name="system">Which plant system the part numbers are looked up in.</param>
    /// <param name="caption">The card's smaller line, e.g. <c>Inventoried with:</c>.</param>
    /// <param name="detail">The card's third line, e.g. <c>VISUAL</c>.</param>
    public static GenericRequestItemOption InventoriedGoods(
        string name,
        GenericRequestPartSystem system,
        string caption,
        string detail) => new(
        Code: $"{InventoriedGoodsGroupCode}-{system.ToString().ToLowerInvariant()}",
        Name: name,
        NeedsPart: true,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: false,
        PromptText: string.Empty,
        AnswerKind: GenericRequestAnswerKind.None,
        AnswerOptions: Array.Empty<string>(),
        MinLength: 0,
        MaxLength: 0,
        AllottedMinutes: null)
    {
        CardCaption = caption,
        CardDetail = detail,
        PartSystem = system,
    };
}
