namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// Which of the four things the job-fill offer is doing, for one request.
/// </summary>
/// <remarks>
/// It only moves forward. A declined offer is answered and is never offered again inside the request it belongs to,
/// because the choice is per request and a refusal is not a defect (FR-003, A3).
/// </remarks>
public enum GenericRequestJobFillOfferState
{
    /// <summary>The step that asks has not loaded, so nothing is known about a job yet.</summary>
    NotChecked,

    /// <summary>A job is running at the work center and the offer is on screen.</summary>
    Offered,

    /// <summary>The offer was answered: accepted and filled, or declined and left blank.</summary>
    Answered,

    /// <summary>The values could not be read after the requester accepted, so nothing was seeded.</summary>
    Unavailable,
}
