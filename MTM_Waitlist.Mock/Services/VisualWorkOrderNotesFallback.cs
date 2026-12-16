using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;

namespace MTM_Waitlist.Mock.Services;

/// <summary>Shape 13, <c>work_order_notes</c>: the work-order-level and selected-operation notes.</summary>
/// <remarks>
/// Added so the Setup dunnage notes scan keeps answering while Infor Visual is unreachable. The mirror holds
/// the decoded notes of every addressable open work order, with the work-order-level note under the empty
/// sequence key.
/// </remarks>
public sealed class VisualWorkOrderNotesFallback
    : VisualReadFallback<VisualWorkOrderNotesRequest, VisualWorkOrderNotesRow>
{
    private static readonly VisualReadShape s_shape = ResolveShape("work_order_notes");

    /// <summary>Creates the fallback.</summary>
    /// <param name="executor">Runs the live read against Infor Visual.</param>
    /// <param name="mySqlHelperServer">Reads the <c>mtm_mock</c> mirror.</param>
    /// <param name="reachability">Supplies the settled reachability verdict the shared read algorithm honours.</param>
    public VisualWorkOrderNotesFallback(
        IVisualQueryExecutor executor,
        IMySqlHelperServer? mySqlHelperServer = null,
        IVisualReachabilityDetector? reachability = null)
        : base(executor, mySqlHelperServer, reachability)
    {
    }

    /// <inheritdoc />
    protected override VisualReadShape Shape => s_shape;

    /// <inheritdoc />
    protected override IReadOnlyDictionary<string, object?> BuildLiveParameters(VisualWorkOrderNotesRequest request) =>
        new Dictionary<string, object?>
        {
            ["NormalizedWorkOrder"] = request.NormalizedWorkOrder ?? string.Empty,
            ["SequenceNumber"] = request.SequenceNumber ?? string.Empty,
        };

    /// <inheritdoc />
    protected override IReadOnlyDictionary<string, object?> BuildCacheParameters(VisualWorkOrderNotesRequest request) =>
        new Dictionary<string, object?>
        {
            ["p_normalized_work_order"] = request.NormalizedWorkOrder ?? string.Empty,
            ["p_sequence_number"] = request.SequenceNumber ?? string.Empty,
        };

    /// <inheritdoc />
    protected override VisualWorkOrderNotesRow MapRow(IReadOnlyDictionary<string, object?> row) => new()
    {
        NoteSource = VisualRowReader.GetString(row, "NoteSource"),
        NoteText = VisualRowReader.GetString(row, "NoteText"),
    };
}
