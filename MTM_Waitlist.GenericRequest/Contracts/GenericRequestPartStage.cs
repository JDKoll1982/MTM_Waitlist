namespace MTM_Waitlist.GenericRequest.Contracts;

/// <summary>
/// The process state the chosen sequence names: finished goods, outside service, work in process, or a state
/// Visual does not record. The part step derives it from the part's available sequences and never asks the
/// requester for it.
/// </summary>
public enum GenericRequestPartStage
{
    /// <summary>An operation the order still has to run, and not its last: the part is work in process.</summary>
    Wip,

    /// <summary>The last available sequence for the part, unless its next resource is OUTSIDE_SERVICE: it produces the finished good.</summary>
    FinishedGood,

    /// <summary>The sequence's next resource is OUTSIDE_SERVICE, even on the last sequence: the part is at outside service.</summary>
    OutsideService,

    /// <summary>Visual records no operation state for the sequence, so the floor is read first.</summary>
    Unknown,
}
