namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>What kind of answer an item's configuration asks for.</summary>
public enum GenericRequestAnswerKind
{
    /// <summary>The item asks nothing.</summary>
    None,

    /// <summary>The item asks for free text.</summary>
    Text,

    /// <summary>The item asks for one of a fixed set of options.</summary>
    Choice,
}
