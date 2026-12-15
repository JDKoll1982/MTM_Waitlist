namespace MTM_Waitlist.Module_Settings.Models;

/// <summary>
/// What parts the requesting work center's active setup job actually has. Drives the
/// conditional-visibility rule for auto-populated canonical Items. Pure value snapshot so
/// picker rules stay testable and DB-free; a caller (Phase 3) maps an
/// <c>IActiveJobItemResolverService</c> snapshot onto these flags.
/// </summary>
public sealed record RequestJobPartAvailability(
    bool HasActiveJob,
    bool HasCoil,
    bool HasFlatstock,
    bool HasDie,
    bool HasComponent,
    bool HasDunnage,
    bool HasScrapDecision)
{
    /// <summary>An empty job (nothing present) — used for offline "no active job" rendering.</summary>
    public static RequestJobPartAvailability None { get; } = new(false, false, false, false, false, false, false);

    /// <summary>A job with every part present — renders all auto-populated items.</summary>
    public static RequestJobPartAvailability All { get; } = new(true, true, true, true, true, true, true)
    {
        HasFinishedGoodsToReturn = true,
        HasNonconformingStockToReturn = true,
        HasWorkInProgressToReturn = true,
        HasOutsideServiceWorkToReturn = true,
    };

    public bool HasAnySubordinate => HasCoil || HasFlatstock || HasDie || HasComponent || HasDunnage;

    /// <summary>
    /// Whether the derivation read the requesting job's part as <b>finished goods</b> — stock completed at a
    /// finished-goods location.
    /// <para>
    /// The <c>pickup-fg</c> Item is the generic product pickup: it is offered when the derivation named work in
    /// progress or subcontracted work for neither of them, so it is what a job offers when its product type could
    /// not be named (see <c>RequestItemPickerRules.ProductPickupItemId</c>). The flag also feeds the card's
    /// <c>Part Type</c> cell.
    /// </para>
    /// </summary>
    public bool HasFinishedGoodsToReturn { get; init; }

    /// <summary>
    /// Whether the requesting job has <b>non-conforming stock</b> to pick up — material sitting at an NCM
    /// location. This is the work the <c>pickup-ncm</c> Item names, and it is a signal of the location the stock
    /// occupies, never of the part's recorded item type (FR-093, FR-094).
    /// </summary>
    public bool HasNonconformingStockToReturn { get; init; }

    /// <summary>
    /// Whether the derivation read the requesting job's part as <b>work in progress</b> — quantity still open on
    /// the work order. The <c>pickup-wip</c> Item is offered exactly when this flag is the derived product type,
    /// beside the card's <c>Part Type</c> cell.
    /// </summary>
    public bool HasWorkInProgressToReturn { get; init; }

    /// <summary>
    /// Whether the requesting job has <b>subcontracted work</b> to pick up — an operation an outside vendor
    /// performs. This is the work the <c>pickup-outside-service</c> Item names (FR-094).
    /// <para>
    /// It is read from the routing (or, when the routing could not be read, from the operation's vendor fields) and
    /// not from the derived item type, because outside service is a resource a WIP tag names on its next-resource
    /// line rather than a type of its own (IT, 2026-11-04). A job with this signal set still reads as work in
    /// process on the card.
    /// </para>
    /// </summary>
    public bool HasOutsideServiceWorkToReturn { get; init; }

    /// <summary>
    /// The requesting job's own work order, as <c>WO-######</c>, or empty when no job is known.
    /// <para>
    /// It travels with the snapshot because the job is the only thing that knows it: a request stores the work
    /// centre it was raised at and the job that was active there, and nothing else on the request carries the
    /// work order itself. A caller that cannot supply one leaves it empty, and the surfaces that show it omit
    /// the row rather than printing something else in its place (FR-002).
    /// </para>
    /// </summary>
    public string WorkOrder { get; init; } = string.Empty;

    /// <summary>The operation sequence the active setup job is set up at, or empty when no job or sequence is known.</summary>
    public string SequenceNumber { get; init; } = string.Empty;

    /// <summary>
    /// The item type the requesting job's part is derived to be — the single derivation behind `Item Type` on
    /// the component Items and `Part Type` on the four returning pickups (FR-091, FR-092).
    /// <para>
    /// It is produced by <c>RequestDispositionResolver</c> and travels with the snapshot so the card reads a
    /// value it was handed rather than running a second derivation of its own (research R1). It is
    /// <see cref="RequestDisposition.Unknown"/> when nothing has been derived — a snapshot built by a caller
    /// that cannot reach the derivation — and the cell is then left out rather than filled with a guess
    /// (FR-089).
    /// </para>
    /// </summary>
    public RequestDisposition Disposition { get; init; } = RequestDisposition.Unknown;

    /// <summary>
    /// What kind of part the requesting job's part is — coil, flatstock, hardware, stamped part, tooling and so on —
    /// read from the plant's own Infor Visual <c>PRODUCT_CODE</c> and <c>COMMODITY_CODE</c>.
    /// <para>
    /// This is a different question from <see cref="Disposition"/>: that one says what <b>state</b> the job's product
    /// is in, this one says what the part <b>is</b>. The card's <c>Part Type</c> cell draws this; the disposition
    /// still decides which product pickup the picker offers. It is
    /// <see cref="RequestPartType.Unknown"/> when neither code named a kind, and the cell is then left out rather
    /// than filled with a guess (FR-089).
    /// </para>
    /// </summary>
    public RequestPartType PartType { get; init; } = RequestPartType.Unknown;

    /// <summary>
    /// The requesting job's component part numbers, in the job's own order (FR-035).
    /// <para>
    /// This is the list an Item whose configuration declares an enumerated answer <b>with no list of its own</b>
    /// draws its choices from — the job-derived path, keyed on the row's declarations and never on the Item's
    /// identity (FR-013). Empty when the job carries no component.
    /// </para>
    /// </summary>
    public IReadOnlyList<string> ComponentPartNumbers { get; init; } = Array.Empty<string>();

    /// <summary>
    /// What is known about each of the job's components, keyed by part number (case-insensitive): its description
    /// and the total quantity on hand. A component the job lists but whose facts could not be read is absent, so
    /// its cell is left out rather than filled with a guess.
    /// </summary>
    public IReadOnlyDictionary<string, RequestComponentFacts> ComponentFacts { get; init; } = NoComponentFacts.Value;

    // Held in a nested type so it is built on first use, whatever order the static members of this record initialise in.
    private static class NoComponentFacts
    {
        public static readonly IReadOnlyDictionary<string, RequestComponentFacts> Value =
            new Dictionary<string, RequestComponentFacts>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>A copy of this snapshot carrying the given component facts, keyed case-insensitively by part number.</summary>
    public RequestJobPartAvailability WithComponentFacts(IEnumerable<KeyValuePair<string, RequestComponentFacts>>? facts) => this with
    {
        ComponentFacts = facts is null
            ? NoComponentFacts.Value
            : facts
                .Where(pair => !string.IsNullOrWhiteSpace(pair.Key))
                .GroupBy(pair => pair.Key.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First().Value, StringComparer.OrdinalIgnoreCase),
    };

    /// <summary>
    /// The number of the coil the requesting job carries (its <c>MMC</c> subordinate), or empty when it has none.
    /// <para>
    /// This is the part a card's identifier names for a request that is <b>about</b> a material the job holds — the
    /// coil Items, the wrong-coil Item and the coil-turn assist — so the second line reads a real part number
    /// instead of falling back to the Item's own display name (FR-005).
    /// </para>
    /// </summary>
    public string CoilPartNumber { get; init; } = string.Empty;

    /// <summary>
    /// The number of the flatstock the requesting job carries (its <c>MMF</c> subordinate), or empty when it has
    /// none. It is the part the flatstock Items' identifier names, read exactly as the coil's is.
    /// </summary>
    public string FlatstockPartNumber { get; init; } = string.Empty;

    /// <summary>
    /// The description the plant records for the coil the job carries, or empty when the job has no coil.
    /// <para>
    /// It is the coil subordinate read's own <c>Description</c> output (FR-088), so `Coil description` resolves
    /// from the snapshot rather than from a second read. Nothing is substituted when it is empty: the cell is
    /// left out instead of being filled with the coil's number or the Item's name (FR-089).
    /// </para>
    /// </summary>
    public string CoilDescription { get; init; } = string.Empty;

    /// <summary>
    /// The average the <b>receiving store</b> holds for the coil's part: <c>receiving_history.quantity</c> averaged
    /// over every row for that part through <c>sp_receiving_history_average_coil_weight</c>, rendered whole pounds
    /// with a unit suffix (FR-030, FR-041). It is what the store has actually weighed, deliberately not Visual's
    /// single <c>PART.WEIGHT</c> figure for the part, and not a weighed figure for this coil either — so the assist
    /// coil turn's `Weight of Coil` answer (<c>input_value</c>) is never read from here (FR-054, FR-086). Empty
    /// when the job has no coil or the store holds no weighted history for the part, and never substituted with a
    /// guess (FR-089).
    /// </summary>
    public string CoilAverageWeight { get; init; } = string.Empty;

    /// <summary>
    /// The dunnage parts assigned to the requesting job, in the job's own order (FR-035).
    /// <para>
    /// This is the list the dunnage step shows as picture cards, and the list an Item whose configuration names
    /// the <c>dunnage</c> list draws its choices from. Empty when the job carries no dunnage — which is also the
    /// condition that keeps the dunnage Items out of the picker entirely.
    /// </para>
    /// </summary>
    public IReadOnlyList<RequestDunnagePart> DunnageParts { get; init; } = Array.Empty<RequestDunnagePart>();

    /// <summary>
    /// The requesting job's own part number — the part its parts are subordinate to, and the part a die is
    /// assigned to (FR-053). It is what the die Items' first line names, so a die request reads which part it is
    /// for rather than only which die it is.
    /// </summary>
    public string JobPartNumber { get; init; } = string.Empty;

    /// <summary>The number of the job's primary die (its <c>FGT</c> part number), or empty when it has no die.</summary>
    public string DieNumber { get; init; } = string.Empty;

    /// <summary>The primary die's location, or empty. Read from the die subordinate row's <c>Location</c> (FR-053).</summary>
    public string DieLocation { get; init; } = string.Empty;

    /// <summary>
    /// The scrap type the requesting job's <b>real</b> scrap decision names, or empty when no decision was made or
    /// the decision was <c>No Scrap</c>. The Scrap Item's card shows this, so its line reads the type the job has
    /// already recorded rather than the Item's own display name (FR-030, FR-031).
    /// </summary>
    public string ScrapType { get; init; } = string.Empty;

    /// <summary>
    /// The lugger the requesting job's scrap is dumped into, as the arrangement read named it, or <see langword="null" />
    /// when nothing names one — the job has no real scrap decision, or its scrap type has no lugger assigned. The
    /// scrap Item's <c>Lugger Location</c> cell reads this, and a null leaves the cell out rather than filling it
    /// with a substitute value (FR-022, FR-025, FR-026).
    /// </summary>
    public string? LuggerLocation { get; init; }

    /// <summary>
    /// The picture that belongs to <see cref="LuggerLocation"/>, resolved where the arrangement was in hand, or
    /// empty when the lugger has none or nothing named one.
    /// </summary>
    /// <remarks>
    /// A lugger's picture is filed under its place in the arrangement rather than under its name, so only the
    /// arrangement can answer which file it is. Carrying the answer here is what lets a waitlist card draw the
    /// lugger beside the cell that names it and in the card's own left spot (owner decision, 2026-10-26). Empty is
    /// not a fault: the card draws the application's one shared placeholder, exactly as it does for a part.
    /// </remarks>
    public string LuggerLocationImagePath { get; init; } = string.Empty;

    /// <summary>
    /// Every die assigned to the requesting job, in the job's own order (FR-054).
    /// <para>
    /// This is the list the die step shows as selectable cards, and the list an Item whose configuration names
    /// the <c>die</c> list draws its choices from. A job whose only die row is the <c>No Die</c> placeholder has
    /// an <b>empty</b> list — the placeholder is how Setup records "this job has no die", so it is not a die
    /// (FR-055).
    /// </para>
    /// </summary>
    public IReadOnlyList<RequestDiePart> Dies { get; init; } = Array.Empty<RequestDiePart>();

    /// <summary>
    /// A copy of this snapshot carrying the job's dies, with rows that carry no die number dropped so a caller can
    /// never offer an empty choice.
    /// </summary>
    public RequestJobPartAvailability WithDies(IEnumerable<RequestDiePart>? dies) => this with
    {
        Dies = dies is null
            ? Array.Empty<RequestDiePart>()
            : dies
                .Where(die => die is not null && !string.IsNullOrWhiteSpace(die.PartNumber))
                .ToArray(),
    };

    /// <summary>
    /// A copy of this snapshot carrying the part's <b>derived</b> item type: the value the card's
    /// <c>Item Type</c> / <c>Part Type</c> cell reads, together with the four returning pickups' gates, which the
    /// same derivation decides (FR-091, FR-094).
    /// <para>
    /// The product pickup gates — finished goods and work in process — come from the job's own production state
    /// (<paramref name="productDisposition"/>), while the non-conforming gate comes from the separate location
    /// signal (<paramref name="hasNonconformingStock"/>). Stock sitting in an NCM location therefore no longer
    /// suppresses the active job's WIP or finished-goods pickup; it is offered beside it. When the optional
    /// arguments are omitted the disposition itself drives both, which keeps direct callers and older snapshots
    /// behaving as before. <see cref="RequestDisposition.Unknown"/> means nothing was derived (no job, no part, or
    /// a read that failed) and sets none of them, which keeps the four hidden rather than inventing an item type
    /// for them (FR-089).
    /// </para>
    /// <para>
    /// <paramref name="isOutsideServiceWork"/> is the routing's own signal, not a disposition: subcontracted work is
    /// picked up with its own Item, and its part still reads as the type the derivation gave (IT, 2026-11-04). When
    /// it is set it wins the gate, so the picker's choice is what it was before outside service stopped being a
    /// type.
    /// </para>
    /// </summary>
    public RequestJobPartAvailability WithDisposition(
        RequestDisposition disposition,
        bool isOutsideServiceWork = false,
        RequestDisposition? productDisposition = null,
        bool? hasNonconformingStock = null)
    {
        var productState = productDisposition ?? disposition;
        return this with
        {
            Disposition = disposition,
            HasFinishedGoodsToReturn = !isOutsideServiceWork && productState == RequestDisposition.FinishedGoods,
            HasNonconformingStockToReturn = !isOutsideServiceWork && (hasNonconformingStock ?? disposition == RequestDisposition.Ncm),
            HasWorkInProgressToReturn = !isOutsideServiceWork && productState == RequestDisposition.WorkInProcess,
            HasOutsideServiceWorkToReturn = isOutsideServiceWork,
        };
    }

    /// <summary>
    /// A copy of this snapshot carrying the part's own derived <b>kind</b>, which is what the card's
    /// <c>Part Type</c> cell draws. It moves nothing else: the disposition and the four returning gates are the
    /// disposition's business, and the picker's choice of product Item is unchanged by what the part is made of.
    /// </summary>
    public RequestJobPartAvailability WithPartType(RequestPartType partType) => this with
    {
        PartType = partType,
    };

    /// <summary>
    /// A copy of this snapshot carrying the job's component part numbers, trimmed and with blanks dropped so a
    /// caller can never offer an empty choice.
    /// </summary>
    public RequestJobPartAvailability WithComponentPartNumbers(IEnumerable<string>? partNumbers) => this with
    {
        ComponentPartNumbers = partNumbers is null
            ? Array.Empty<string>()
            : partNumbers
                .Where(part => !string.IsNullOrWhiteSpace(part))
                .Select(part => part.Trim())
                .ToArray(),
    };

    /// <summary>
    /// A copy of this snapshot carrying the job's assigned dunnage parts, with parts that carry no part number
    /// dropped so a caller can never offer an empty choice.
    /// </summary>
    public RequestJobPartAvailability WithDunnageParts(IEnumerable<RequestDunnagePart>? parts) => this with
    {
        DunnageParts = parts is null
            ? Array.Empty<RequestDunnagePart>()
            : parts
                .Where(part => part is not null && !string.IsNullOrWhiteSpace(part.PartNumber))
                .ToArray(),
    };
}
