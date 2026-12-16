namespace MTM_Waitlist.Mock.Models;

/// <summary>One result row of read shape 13, <c>work_order_notes</c>.</summary>
public sealed record VisualWorkOrderNotesRow
{
    /// <summary><c>WorkOrder</c> for the order-level note, or <c>Operation</c> for the selected operation's note.</summary>
    public string NoteSource { get; init; } = string.Empty;

    /// <summary>The decoded note text.</summary>
    public string NoteText { get; init; } = string.Empty;
}
