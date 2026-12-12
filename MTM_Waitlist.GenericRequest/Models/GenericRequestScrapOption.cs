namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>One scrap type the request can be for.</summary>
/// <param name="ScrapType">
/// The type's name, in the wording the plant's list or the arrangement holds it. It is the whole of the choice:
/// the requester is picking what is being collected, and the lugger it goes to is the card's to name, not the
/// picker's (FR-002, FR-006).
/// </param>
public sealed record GenericRequestScrapOption(string ScrapType)
{
    /// <summary>The one-line description the card draws under the type's name, or empty when none is shipped.</summary>
    public string Description => GenericRequestScrapCatalogue.For(ScrapType).Description;

    /// <summary>The illustration the card draws beside the type's name, or empty when none is shipped.</summary>
    /// <remarks>
    /// It is an illustration packaged with the app, not a photographed part: a scrap type is a fixed piece of the
    /// flow, so it draws the same picture on every machine and is never resolved through the part picture store.
    /// </remarks>
    public string IllustrationPath => GenericRequestScrapCatalogue.For(ScrapType).IllustrationPath;
}
