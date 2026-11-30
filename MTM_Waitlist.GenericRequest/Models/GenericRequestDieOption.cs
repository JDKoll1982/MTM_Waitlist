using CommunityToolkit.Mvvm.ComponentModel;

using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>A die the search matched.</summary>
/// <param name="DieNumber">The die's Infor Visual number, which is what the request stores.</param>
/// <param name="Description">The die's own description, as Visual records it. The plant's placeholder text is kept
/// rather than rewritten, because here it describes a die that exists and has no home yet (FR-009).</param>
/// <param name="Location">Where the die lives, or empty when Visual records none.</param>
public sealed partial class GenericRequestDieOption(string dieNumber, string description, string location)
    : ObservableObject
{
    /// <summary>The die's Infor Visual number, which is what the request stores.</summary>
    public string DieNumber { get; } = dieNumber;

    /// <summary>The die's own description, as Visual records it.</summary>
    public string Description { get; } = description;

    /// <summary>Where the die lives, or empty when Visual records none.</summary>
    public string Location { get; } = location;

    /// <summary>
    /// The part this die was found through, or empty when the requester searched a die number instead. A generic
    /// request has no job, so this is the only place the board can learn which part the die is for; the request
    /// card writes the two together (owner decision, 2026-11-23).
    /// </summary>
    public string PartNumber { get; init; } = string.Empty;

    /// <summary>
    /// What the row draws for the location: the location itself, or the step's wording for a die whose home Visual
    /// does not record. Never empty, so no result row can draw a blank location (FR-006, SC-005).
    /// </summary>
    public string LocationText => string.IsNullOrWhiteSpace(Location)
        ? "GenericRequest_Die_Location_None.Text".GetLocalized()
        : Location.Trim();

    /// <summary>
    /// The whole card as one accessible name, because a card is one choice: a screen reader should read the die and
    /// its details together rather than announcing three loose pieces of text inside it.
    /// </summary>
    public string CardName => Description.Length == 0
        ? $"{DieNumber}. {LocationText}"
        : $"{DieNumber}. {Description}. {LocationText}";

    /// <summary>
    /// Whether this die is one of the requester's choices. A die request may be for several dies, so a row is a
    /// choice that is marked and unmarked rather than the step's single selection (FR-010).
    /// </summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
