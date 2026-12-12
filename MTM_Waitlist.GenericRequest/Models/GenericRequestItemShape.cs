namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// One of the questions a generic request can ask.
/// </summary>
/// <remarks>
/// A shape is a question, not a catalogue row. One card asks each of these, and the stored item code the request
/// carries is derived from the shape and what the requester answers, never picked from a list of synonyms. The
/// <see cref="Thing"/> shape is retired from the catalogue (owner direction, 2026-12-11): the fixed things it offered
/// are moving to the receiving application, and the value stays so a stored code can still be placed.
/// </remarks>
public enum GenericRequestItemShape
{
    /// <summary>A part, the sequence it stands at, what is on hand, and how many.</summary>
    Part,

    /// <summary>One die, or several.</summary>
    Die,

    /// <summary>A dunnage type, then the part that stands in for it — the card now called Non-Inventoried.</summary>
    Dunnage,

    /// <summary>One scrap type.</summary>
    Scrap,

    /// <summary>A fixed thing at the work centre: a riser table, a hopper, or the job's own product.</summary>
    Thing,

    /// <summary>A short description, for anything the cards cannot say.</summary>
    Other,
}
