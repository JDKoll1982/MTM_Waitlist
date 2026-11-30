namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>One scrap type the request can be for.</summary>
/// <param name="ScrapType">
/// The type's name, in the wording the plant's list or the arrangement holds it. It is the whole of the choice:
/// the requester is picking what is being collected, and the lugger it goes to is the card's to name, not the
/// picker's (FR-002, FR-006).
/// </param>
public sealed record GenericRequestScrapOption(string ScrapType);
