namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>A part the fuzzy die search matched, before its dies are shown.</summary>
/// <param name="PartNumber">The exact part number, which is what the die search is then asked for.</param>
/// <param name="Description">The part's description, or empty when Infor Visual holds none.</param>
public sealed record GenericRequestDiePartOption(string PartNumber, string Description)
{
    /// <summary>The card's accessible name: the exact part number and its description together.</summary>
    public string CardName => Description.Length == 0
        ? PartNumber
        : $"{PartNumber}. {Description}";

    public override string ToString() => PartNumber;
}
