using System.Globalization;

using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>A part the fuzzy die search matched, before its dies are shown.</summary>
/// <param name="PartNumber">The exact part number, which is what the die search is then asked for.</param>
/// <param name="DieCount">How many real dies the part has.</param>
/// <param name="DieNumber">The die's FGT number when the part has exactly one die, or empty otherwise.</param>
/// <param name="DieLocation">The die's home location when the part has exactly one die, or empty otherwise.</param>
public sealed record GenericRequestDiePartOption(
    string PartNumber,
    int DieCount,
    string DieNumber,
    string DieLocation)
{
    public bool HasMultipleDies => DieCount > 1;

    public bool HasSingleDie => DieCount == 1;

    /// <summary>The same component glyph the part picker draws on its Infor Visual rows.</summary>
    public string Glyph => GenericRequestPartGlyphs.Component;

    /// <summary>How many dies the part has, drawn only when there is more than one.</summary>
    public string DieCountText => HasMultipleDies
        ? string.Format(
            CultureInfo.CurrentCulture,
            "GenericRequest_Die_Part_DieCount.Text".GetLocalized(),
            DieCount)
        : string.Empty;

    /// <summary>The single die's FGT number, or empty when the part has several dies.</summary>
    public string DieNumberText => HasSingleDie ? DieNumber : string.Empty;

    /// <summary>The single die's location, or the step's wording when Visual records none.</summary>
    public string DieLocationText => HasSingleDie
        ? string.IsNullOrWhiteSpace(DieLocation)
            ? "GenericRequest_Die_Location_None.Text".GetLocalized()
            : DieLocation.Trim()
        : string.Empty;

    /// <summary>The whole card as one accessible name.</summary>
    public string CardName => HasSingleDie
        ? $"{PartNumber}. {DieNumberText}. {DieLocationText}"
        : $"{PartNumber}. {DieCountText}";

    public override string ToString() => PartNumber;
}
