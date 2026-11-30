namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// The job the offer is about, as far as naming it goes.
/// </summary>
/// <remarks>
/// A job is named before its values are asked for: the offer has to say which job it means, and reading the values
/// first would decide for the requester what FR-002 says they decide (research R5).
/// </remarks>
public sealed class GenericRequestJobFillCandidate
{
    /// <summary>The running job's work order, which is what the offer names.</summary>
    public string WorkOrder { get; init; } = string.Empty;
}
