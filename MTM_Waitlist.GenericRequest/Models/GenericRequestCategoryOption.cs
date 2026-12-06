using CommunityToolkit.Mvvm.ComponentModel;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>A request category offered by a work center.</summary>
/// <param name="Code">The category's stable catalog code, which is what its items are grouped by.</param>
/// <param name="Name">The name a person reads.</param>
/// <param name="Description">One line saying what the category covers.</param>
/// <remarks>
/// A category is drawn as a card the requester clicks, and the click leaves the step, so the card carries no chosen
/// state: there is no moment at which a chosen card is on screen for anyone to look at.
/// </remarks>
public sealed partial class GenericRequestCategoryOption(string code, string name, string description)
    : ObservableObject
{
    /// <summary>The category's stable catalog code, which is what its items are grouped by.</summary>
    public string Code { get; } = code;

    /// <summary>The name a person reads.</summary>
    public string Name { get; } = name;

    /// <summary>One line saying what the category covers.</summary>
    public string Description { get; } = description;
}
