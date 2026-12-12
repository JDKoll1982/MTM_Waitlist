namespace MTM_Waitlist.GenericRequest.ViewModels;

/// <summary>One label and the answer beside it, on the review step.</summary>
/// <param name="Label">What the row is about, ready to draw.</param>
/// <param name="Value">The answer, ready to draw.</param>
/// <param name="Glyph">The Fluent glyph that says what kind of answer the row carries.</param>
/// <param name="IsPill">Whether the answer is short enough to draw as a pill beside the label.</param>
/// <param name="IsCopyable">Whether the answer is a value someone is likely to write down or paste elsewhere.</param>
/// <param name="ShowsDivider">Whether the hairline above the row is drawn; the first row has nothing above it.</param>
public sealed record GenericRequestSummaryRow(
    string Label,
    string Value,
    string Glyph = "",
    bool IsPill = false,
    bool IsCopyable = false,
    bool ShowsDivider = true)
{
    /// <summary>Whether the answer is drawn as plain text rather than inside a pill.</summary>
    public bool IsPlain => !IsPill;
}
