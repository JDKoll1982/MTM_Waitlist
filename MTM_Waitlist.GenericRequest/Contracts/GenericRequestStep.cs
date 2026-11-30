namespace MTM_Waitlist.GenericRequest.Contracts;

/// <summary>
/// One step of a generic request, in the order the flow normally visits them.
/// </summary>
/// <remarks>
/// The order here is the nominal order. <see cref="Services.GenericRequestFlowRules"/> decides which steps a
/// particular request actually visits, because dunnage, scrap and die are only reached when the item needs them.
/// </remarks>
public enum GenericRequestStep
{
    WorkCenter,
    Category,
    Item,
    Part,
    Dunnage,
    Scrap,
    Die,
    Details,
    Summary,
    Result,
}

