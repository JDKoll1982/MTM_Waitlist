namespace MTM_Waitlist.Mock.Models;

/// <summary>The input of read shape 13, <c>work_order_notes</c>.</summary>
/// <param name="NormalizedWorkOrder">The canonical <c>WO-######</c> key.</param>
/// <param name="SequenceNumber">The selected operation sequence; the work-order-level note is returned for every sequence.</param>
public sealed record VisualWorkOrderNotesRequest(string NormalizedWorkOrder, string SequenceNumber);
