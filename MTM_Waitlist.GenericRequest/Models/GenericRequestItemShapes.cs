using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// What a shape is called, what its card asks, which extra steps its request needs, and the stored item codes it can
/// produce.
/// </summary>
/// <param name="Shape">Which of the six questions this is.</param>
/// <param name="TitleKey">The resource key for the card's title.</param>
/// <param name="Title">The approved title, shown when the key does not resolve.</param>
/// <param name="CaptionKey">The resource key for the card's one-line caption.</param>
/// <param name="Caption">The approved caption, shown when the key does not resolve.</param>
/// <param name="NeedsPart">Whether a request of this shape asks for a proved part by default.</param>
/// <param name="NeedsDunnage">Whether it asks for the dunnage page.</param>
/// <param name="NeedsScrap">Whether it asks for the scrap page.</param>
/// <param name="NeedsDie">Whether it asks for the die page.</param>
/// <param name="Produces">
/// Every stored item code this shape can record in its category. It is the evidence that no code was dropped: a code
/// no shape produces is a code the flow can no longer raise.
/// </param>
public sealed record GenericRequestItemShapeDefinition(
    GenericRequestItemShape Shape,
    string TitleKey,
    string Title,
    string CaptionKey,
    string Caption,
    bool NeedsPart,
    bool NeedsDunnage,
    bool NeedsScrap,
    bool NeedsDie,
    string[] Produces);

/// <summary>
/// One answer the thing card offers.
/// </summary>
/// <param name="LabelKey">The resource key for the answer a person reads.</param>
/// <param name="Label">The approved answer, shown when the key does not resolve.</param>
/// <param name="ItemCode">The stored item code this answer records, or null when the part step derives it.</param>
/// <param name="AsksProductKind">
/// Whether choosing this answer sends the request down the part step's product questions, which is what turns it
/// into one of the four product codes.
/// </param>
public sealed record GenericRequestThingChoice(
    string LabelKey,
    string Label,
    string? ItemCode,
    bool AsksProductKind);

/// <summary>
/// The shapes each category offers, and the stored codes each one records.
/// </summary>
/// <remarks>
/// <para>
/// This is what the item step draws. The catalogue in <c>RequestItemCatalog</c> stays the stored vocabulary at its
/// twenty-four rows, because the queue, the reports and the work-order picker all read it; what shrinks is what the
/// generic flow offers, from twenty rows to the handful of questions below.
/// </para>
/// <para>
/// <b>The part card names a number, and that number's classification decides the rest.</b> The plant's classification
/// of a proved number decides whether it is a coil, a flatstock, a component or one of the four product codes, so the
/// part step is the one route to a product.
/// </para>
/// <para>
/// <b>A shape is offered only where its outcome can be stored.</b> Deliver has no scrape item, so it offers no scrap
/// card. Offering one would mean inventing a code with no seeded configuration, which makes the whole step report
/// unavailable.
/// </para>
/// <para>
/// <b>The thing card is retired</b> (owner direction, 2026-12-11). Its fixed things — a riser table, a hopper and the
/// finished product — are being added to the receiving application, and the card that stands for the work centre's
/// non-catalogued items is <c>Non-Inventoried</c>. The machinery below stays because the four product codes are still
/// stored and still derived by the part step.
/// </para>
/// </remarks>
public static class GenericRequestItemShapes
{
    /// <summary>The card titles, exactly as they are pinned.</summary>
    public const string PartTitle = "Part";

    public const string DieTitle = "Die";

    /// <summary>
    /// The card that used to be called <c>Dunnage</c>. It now stands for everything the work centre holds that is not
    /// a catalogued part — dunnage, tables, risers and the rest — because those are the things the receiving
    /// application is being extended to hold (owner direction, 2026-12-11).
    /// </summary>
    public const string NonInventoriedTitle = "Non-Inventoried";

    public const string ScrapTitle = "Scrap";

    public const string ThingTitle = "Thing at this work centre";

    public const string OtherTitle = "Other";

    private static readonly GenericRequestItemShapeDefinition s_partPickup = new(
        GenericRequestItemShape.Part,
        "GenericRequest_Item_Card_Part.Text",
        PartTitle,
        "GenericRequest_Item_Card_Part_Caption.Text",
        "a part, its sequence, how many",
        NeedsPart: true,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: false,
        ["pickup-coil", "pickup-component"]);

    private static readonly GenericRequestItemShapeDefinition s_partDeliver = new(
        GenericRequestItemShape.Part,
        "GenericRequest_Item_Card_Part.Text",
        PartTitle,
        "GenericRequest_Item_Card_Part_Caption.Text",
        "a part, its sequence, how many",
        NeedsPart: true,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: false,
        [
            "deliver-coil",
            "deliver-flatstock",
            "deliver-component",
            "deliver-wrong-coil",
            "deliver-wrong-flatstock",
        ]);

    private static readonly GenericRequestItemShapeDefinition s_diePickup = new(
        GenericRequestItemShape.Die,
        "GenericRequest_Item_Card_Die.Text",
        DieTitle,
        "GenericRequest_Item_Card_Die_Caption.Text",
        "one die, or several",
        NeedsPart: false,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: true,
        ["pickup-die"]);

    private static readonly GenericRequestItemShapeDefinition s_dieDeliver = new(
        GenericRequestItemShape.Die,
        "GenericRequest_Item_Card_Die.Text",
        DieTitle,
        "GenericRequest_Item_Card_Die_Caption.Text",
        "one die, or several",
        NeedsPart: false,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: true,
        ["deliver-die"]);

    private static readonly GenericRequestItemShapeDefinition s_dunnagePickup = new(
        GenericRequestItemShape.Dunnage,
        "GenericRequest_Item_Card_NonInventoried.Text",
        NonInventoriedTitle,
        "GenericRequest_Item_Card_NonInventoried_Caption.Text",
        "tables, risers, banding, etc.",
        NeedsPart: false,
        NeedsDunnage: true,
        NeedsScrap: false,
        NeedsDie: false,
        ["pickup-dunnage"]);

    private static readonly GenericRequestItemShapeDefinition s_dunnageDeliver = new(
        GenericRequestItemShape.Dunnage,
        "GenericRequest_Item_Card_NonInventoried.Text",
        NonInventoriedTitle,
        "GenericRequest_Item_Card_NonInventoried_Caption.Text",
        "tables, risers, banding, etc.",
        NeedsPart: false,
        NeedsDunnage: true,
        NeedsScrap: false,
        NeedsDie: false,
        ["deliver-dunnage"]);

    private static readonly GenericRequestItemShapeDefinition s_scrap = new(
        GenericRequestItemShape.Scrap,
        "GenericRequest_Item_Card_Scrap.Text",
        ScrapTitle,
        "GenericRequest_Item_Card_Scrap_Caption.Text",
        "one scrap type",
        NeedsPart: false,
        NeedsDunnage: false,
        NeedsScrap: true,
        NeedsDie: false,
        ["pickup-scrap"]);

    private static readonly GenericRequestItemShapeDefinition s_other = new(
        GenericRequestItemShape.Other,
        "GenericRequest_Item_Card_Other.Text",
        OtherTitle,
        "GenericRequest_Item_Card_Other_Caption.Text",
        "described in your own words",
        NeedsPart: false,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: false,
        ["other"]);

    /// <summary>
    /// The four product item codes the part step derives from the number and kind it already asks. No card produces
    /// them, so the card that owns one is the Part card — the card the part step is behind — and a draft that holds one
    /// reopens there instead of on no card at all.
    /// </summary>
    public static readonly string[] PartDerivedCodes =
        ["pickup-fg", "pickup-ncm", "pickup-wip", "pickup-outside-service"];

    /// <summary>
    /// The shapes a category offers, in the order its cards are drawn. A category the catalogue does not name offers
    /// the one shape every category carries.
    /// </summary>
    /// <remarks>
    /// The <c>Thing at this work centre</c> card is retired (owner direction, 2026-12-11): the fixed things it offered
    /// — a riser table, a hopper and the finished product — are being added to the receiving application, and the
    /// card that stands for those items is <c>Non-Inventoried</c>. A request that was raised as one of the four
    /// product codes still reopens on the Part card, because the part step is what derives them.
    /// </remarks>
    /// <param name="category">The chosen category, e.g. <c>Pickup</c>.</param>
    public static GenericRequestItemShapeDefinition[] For(string? category)
    {
        var name = (category ?? string.Empty).Trim();

        if (string.Equals(name, RequestCategory.Pickup.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return [s_partPickup, s_diePickup, s_dunnagePickup, s_scrap, s_other];
        }

        if (string.Equals(name, RequestCategory.Deliver.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return [s_partDeliver, s_dieDeliver, s_dunnageDeliver, s_other];
        }

        return [s_other];
    }

    /// <summary>The shape's definition for a category, or null when that category does not offer it.</summary>
    /// <param name="category">The chosen category, e.g. <c>Pickup</c>.</param>
    /// <param name="shape">Which of the six questions.</param>
    public static GenericRequestItemShapeDefinition? Find(string? category, GenericRequestItemShape shape) =>
        For(category).FirstOrDefault(definition => definition.Shape == shape);

    /// <summary>
    /// The shape whose thing card offers a finished product, which decides where the four product codes are
    /// chosen.
    /// </summary>
    /// <param name="category">The chosen category, e.g. <c>Pickup</c>.</param>
    public static bool OffersFinishedProduct(string? category) =>
        ProducedCodes(category).Any(code => code is "pickup-fg" or "pickup-ncm" or "pickup-wip" or "pickup-outside-service");

    /// <summary>
    /// The answers the thing card offers on a category: the two fixed things, plus the finished product where the
    /// category has one.
    /// </summary>
    /// <param name="category">The chosen category, e.g. <c>Pickup</c>.</param>
    /// <remarks>
    /// A fixed thing carries the stored code it records and asks for nothing more. The finished product carries no
    /// code: the part number and the kind the part step already asks decide which of the four product codes the
    /// request becomes, so a product has one route through the flow instead of four.
    /// </remarks>
    public static GenericRequestThingChoice[] ThingChoices(string? category)
    {
        if (Find(category, GenericRequestItemShape.Thing) is not { } thing)
        {
            return [];
        }

        var choices = new List<GenericRequestThingChoice>();

        AddFixedChoice(choices, thing, "GenericRequest_Item_Card_Thing_RiserTable.Text", "Riser table", "riser-table");
        AddFixedChoice(choices, thing, "GenericRequest_Item_Card_Thing_Hopper.Text", "Hopper", "hopper");

        if (OffersFinishedProduct(category))
        {
            choices.Add(new GenericRequestThingChoice(
                "GenericRequest_Item_Card_Thing_Product.Text",
                "Finished product",
                ItemCode: null,
                AsksProductKind: true));
        }

        return [.. choices];
    }

    private static void AddFixedChoice(
        List<GenericRequestThingChoice> choices,
        GenericRequestItemShapeDefinition thing,
        string key,
        string label,
        string suffix)
    {
        var code = thing.Produces.FirstOrDefault(
            produced => produced.EndsWith($"-{suffix}", StringComparison.OrdinalIgnoreCase));

        if (code is not null)
        {
            choices.Add(new GenericRequestThingChoice(key, label, code, AsksProductKind: false));
        }
    }

    /// <summary>
    /// The cards the item step draws for a category: one per shape, in order, carrying the question each one asks.
    /// </summary>
    /// <param name="category">The chosen category, e.g. <c>Pickup</c>.</param>
    /// <param name="configuredItems">
    /// The category's configured catalogue rows, as the data seam read them. They are needed for the one thing the
    /// shapes cannot know: which question, length limit and allotment a shape inherits when it stands for exactly one
    /// stored code.
    /// </param>
    /// <param name="partSystem">Which plant system the part card looks its number up in first.</param>
    public static GenericRequestItemOption[] CardsFor(
        string? category,
        IEnumerable<GenericRequestItemOption>? configuredItems,
        GenericRequestPartSystem partSystem)
    {
        var configured = (configuredItems ?? []).ToArray();
        var thingChoices = ThingChoices(category);
        var cards = new List<GenericRequestItemOption>();

        foreach (var definition in For(category))
        {
            cards.Add(GenericRequestItemOption.ForShape(
                definition,
                definition.Shape == GenericRequestItemShape.Part ? partSystem : null,
                definition.Shape == GenericRequestItemShape.Thing ? thingChoices : null,
                ConfiguredItemFor(definition, configured)));
        }

        return [.. cards];
    }

    /// <summary>
    /// The one configured row a shape stands for, or null when it stands for none or for several.
    /// </summary>
    private static GenericRequestItemOption? ConfiguredItemFor(
        GenericRequestItemShapeDefinition definition,
        GenericRequestItemOption[] configured) =>
        definition.Produces.Length == 1
            ? configured.FirstOrDefault(
                item => string.Equals(item.Code, definition.Produces[0], StringComparison.OrdinalIgnoreCase))
            : null;

    /// <summary>
    /// Every stored item code the category's shapes can produce, which is what a test compares against the
    /// catalogue.
    /// </summary>
    /// <param name="category">The chosen category, e.g. <c>Pickup</c>.</param>
    public static string[] ProducedCodes(string? category) =>
        [.. For(category).SelectMany(definition => definition.Produces).Distinct(StringComparer.OrdinalIgnoreCase)];
}
