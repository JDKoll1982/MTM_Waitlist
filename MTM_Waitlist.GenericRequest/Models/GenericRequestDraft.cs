using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// The answers given so far. One step writes its own answer and no step clears another's, so going back keeps
/// everything already chosen.
/// </summary>
public sealed class GenericRequestDraft
{
    /// <summary>The work center the request belongs to.</summary>
    public string WorkCenter { get; set; } = string.Empty;

    /// <summary>The building the chosen work center stands in, which is what the request is filed under.</summary>
    public string Building { get; set; } = string.Empty;

    /// <summary>
    /// The job a generic request's values were taken from, or null when no job filled it.
    /// </summary>
    /// <remarks>
    /// It records where an answer came from, never what the request is: the identity stays the work center and the
    /// stated item, so a filled request is still a generic request (FR-011). The fill's own flags say whether each
    /// answer is still the job's, and they are cleared when the requester changes that answer (FR-007).
    /// </remarks>
    public GenericRequestJobFill? JobFill { get; set; }

    /// <summary>
    /// Whether the offer has been answered for this request, by accepting it or by declining it.
    /// </summary>
    /// <remarks>
    /// The choice belongs to one request and is asked once: a declined offer is not a failure and is not shown again
    /// on every later step, and a second request at the same work center is offered again because its draft is new
    /// (FR-003, A3, A7).
    /// </remarks>
    public bool JobFillAnswered { get; set; }

    /// <summary>The category the requester chose.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>The item's display name, which is what the summary and the card say.</summary>
    public string ItemName { get; set; } = string.Empty;

    /// <summary>The item's stable catalog code, which is what the store is written from.</summary>
    public string ItemCode { get; set; } = string.Empty;

    /// <summary>
    /// The answer the item's own configuration asked for, or empty when the item asks nothing. This is the value
    /// the request is about, and the one a generic card states (FR-007, FR-023).
    /// </summary>
    public string Answer { get; set; } = string.Empty;

    /// <summary>
    /// The allotment configured for the chosen item, or null when it configures none. Null is not zero: the review
    /// states no estimate rather than invent a default (FR-013, FR-014).
    /// </summary>
    public int? EstimatedMinutes { get; set; }

    /// <summary>
    /// Every warning the requester accepted, in the order they were shown. Empty when none was shown, which is not
    /// the same as a warning that was shown and dismissed (FR-019).
    /// </summary>
    public List<string> AcceptedWarnings { get; } = new();

    public string PartNumber { get; set; } = string.Empty;

    /// <summary>
    /// The stated part's own description, as the system that supplied the part gave it: Visual's part description, or
    /// the operation's name for a floor card. It travels onto the request so a reader of the queue sees what the part
    /// is without asking either plant system again (owner direction, 2026-12-07).
    /// </summary>
    public string PartDescription { get; set; } = string.Empty;

    /// <summary>
    /// How many skids the requester says they need, as the four returning pickups declare and their cards draw.
    /// Empty when the item does not ask, or the requester left it unsaid.
    /// </summary>
    public string SkidCount { get; set; } = string.Empty;

    /// <summary>
    /// Why the requester is bringing the material that should have been there, as the two wrong-material deliveries
    /// declare it. Required for those items and empty for every other.
    /// </summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>
    /// What kind of part the plant says <see cref="PartNumber"/> is, or
    /// <see cref="MTM_Waitlist.Module_Settings.Models.RequestPartType.Unknown"/> when nothing said. The part step
    /// records it from the plant's own classification, and the flow and the request's item read it rather than
    /// guessing a kind from the number.
    /// </summary>
    public RequestPartType PartType { get; set; } = RequestPartType.Unknown;

    /// <summary>
    /// Where the product is in the plant's flow, when the stated part is the job's own product. The part number says
    /// what the part is; this says where it is, which is what the four finished-product pickups used to ask on a card
    /// of their own.
    /// </summary>
    public GenericRequestProductState ProductState { get; set; } = GenericRequestProductState.Unknown;

    /// <summary>
    /// Whether the requester said the stock is non-conforming. It is a location state, so it is stated rather than
    /// derived, and it outranks the product state when the request is a pickup.
    /// </summary>
    public bool IsNonConforming { get; set; }

    /// <summary>
    /// Whether the requester is bringing the material that should have been there rather than the one that was.
    /// </summary>
    /// <remarks>
    /// Only Deliver has an item for this, and only for a material: it selects between the two wrong-material codes that
    /// already exist, so it is an answer about which of two stored items the request is, not a new kind of request.
    /// </remarks>
    public bool IsWrongMaterial { get; set; }

    /// <summary>
    /// Which plant system the part is looked up in, chosen on the item step, or null for an item that carries no part.
    /// </summary>
    /// <remarks>
    /// A choice about where to search, never about what the part is: the kind is the plant's classification. It is
    /// null for every item whose card names the thing itself (a die, a dunnage part, a scrap type).
    /// </remarks>
    public GenericRequestPartSystem? PartSystem { get; set; }

    /// <summary>
    /// The system that supplied the accepted part card, or null before a part is accepted. This is the column the
    /// requester picked the part from, never the system that happened to answer its quantity.
    /// </summary>
    public SequenceSource? PartSource { get; set; }

    /// <summary>
    /// The stage the chosen sequence's operation state gave, derived by the quantity read and never chosen by the
    /// requester (FR-009, FR-012).
    /// </summary>
    public GenericRequestPartStage PartStage { get; set; } = GenericRequestPartStage.Unknown;

    public string Sequence { get; set; } = string.Empty;

    /// <summary>
    /// Which systems supplied the chosen sequence, joined in the order the list showed them. This is what the
    /// request records (FR-016).
    /// </summary>
    public string SequenceSource { get; set; } = string.Empty;

    /// <summary>
    /// The quantity reading for the chosen sequence: a figure with the system that answered, or not inventoried.
    /// Null until a sequence is chosen, and cleared whenever the part changes (FR-008).
    /// </summary>
    public GenericRequestQuantityReading? QuantityReading { get; set; }

    public string DunnageType { get; set; } = string.Empty;

    public string DunnagePart { get; set; } = string.Empty;

    /// <summary>The waitlist name shown for <see cref="DunnagePart"/>; the part number stays the internal identity.</summary>
    public string DunnageName { get; set; } = string.Empty;

    public string ScrapType { get; set; } = string.Empty;

    public string DieNumber { get; set; } = string.Empty;

    /// <summary>
    /// Every die the requester chose, in the order they chose them. A die request may be for several dies, and each
    /// one becomes its own request, so the whole list is kept and <see cref="DieNumber"/> stays the first of them for
    /// the screens that read a single die (FR-010, FR-011).
    /// </summary>
    public List<GenericRequestDieOption> SelectedDies { get; } = new();

    public double Quantity { get; set; } = 1;

    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Whether the chosen item asks for a proved part. False here means the item states a configured answer or
    /// nothing at all, so the part step is not visited (FR-007, FR-012).
    /// </summary>
    public bool RequiresPart { get; set; }

    /// <summary>Whether the chosen item asks for the dunnage page.</summary>
    public bool RequiresDunnage { get; set; }

    /// <summary>Whether the chosen item asks for the scrap page.</summary>
    public bool RequiresScrap { get; set; }

    /// <summary>Whether the chosen item asks for the die page.</summary>
    public bool RequiresDie { get; set; }

    /// <summary>
    /// The request number the result step shows once the request has been raised: the store's own identifier for the
    /// request, which is also what the board targets it by.
    /// </summary>
    public string RaisedRequestNumber { get; set; } = string.Empty;

    /// <summary>
    /// How many requests the last raise produced. A die request raises one per chosen die, so the result step says
    /// how many landed instead of naming one and leaving the others unsaid (FR-011).
    /// </summary>
    public int RaisedRequestCount { get; set; }

    /// <summary>
    /// What the result step shows. The raise attempt decides it, so an unraised request reads empty, a request the
    /// store accepted reads populated, and a failed one reads unavailable with the attempt time and a retry.
    /// </summary>
    public GenericRequestPresentation ResultPresentation { get; set; } = GenericRequestPresentation.Empty;

    /// <summary>Why the raise attempt did not land, in plain language, or empty when it did or has not been tried.</summary>
    public string ResultMessage { get; set; } = string.Empty;

    /// <summary>When the raise attempt was made, in UTC, so the result step can show it beside a retry.</summary>
    public DateTimeOffset? ResultAttemptedAtUtc { get; set; }

    /// <summary>
    /// Whether the last raise attempt was refused because the queue already holds an active request for the same
    /// thing. It is what tells the result step's duplicate outcome from a write that failed, and only the attempt
    /// that just ran can set it.
    /// </summary>
    public bool ResultWasDuplicate { get; set; }
}
