namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>What the queue did with one generic request.</summary>
public enum GenericRequestSubmitStatus
{
    /// <summary>The store accepted the request.</summary>
    Raised,

    /// <summary>An active matching request already exists, so this one was not raised. A refusal, not a fault.</summary>
    DuplicateWarningRequired,

    /// <summary>The request was refused before any write, because it did not describe something raisable.</summary>
    ValidationFailure,

    /// <summary>The store refused the write or could not be reached.</summary>
    PersistenceFailure,
}
