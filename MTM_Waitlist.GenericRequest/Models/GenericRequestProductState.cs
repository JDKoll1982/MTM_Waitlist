using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// Where the product is in the plant's own flow, as the requester states it on the part step.
/// </summary>
/// <remarks>
/// <para>
/// The four product pickups used to be four cards on the item step, each naming its own disposition. That meant a
/// person chose a disposition before they had said which part they wanted, and the same part could be asked for twice.
/// The part number is now stated first, and this answers the one question the number cannot: a finished good, work in
/// process, and work sitting at a subcontractor are the same number in three different places.
/// </para>
/// <para>
/// Non-conforming stock is deliberately not a member. It is a state of the location the stock occupies rather than of
/// the work, so it is the checkbox beside this choice, not a fourth answer to it.
/// </para>
/// </remarks>
public enum GenericRequestProductState
{
    /// <summary>Nothing has been said yet.</summary>
    Unknown,

    /// <summary>The product is finished and ready to be collected.</summary>
    Finished,

    /// <summary>The product is still work in process in the plant.</summary>
    InProcess,

    /// <summary>The product is at the outside-service vendor.</summary>
    OutsideService,
}

/// <summary>The words the part step prints for each product state, in the one place that decides them.</summary>
public static class GenericRequestProductStateNames
{
    /// <summary>The state's name as a choice prints it.</summary>
    public static string Of(GenericRequestProductState state) => state switch
    {
        GenericRequestProductState.Finished => Resolve("GenericRequest_Part_ProductState_Finished.Text", "Finished product"),
        GenericRequestProductState.InProcess => Resolve("GenericRequest_Part_ProductState_InProcess.Text", "Work in process"),
        GenericRequestProductState.OutsideService => Resolve("GenericRequest_Part_ProductState_OutsideService.Text", "At outside service"),
        _ => string.Empty,
    };

    /// <summary>Every state a requester may choose, in the order the step offers them.</summary>
    public static IReadOnlyList<GenericRequestProductState> Choices { get; } =
        new GenericRequestProductState[]
        {
            GenericRequestProductState.Finished,
            GenericRequestProductState.InProcess,
            GenericRequestProductState.OutsideService,
        };

    private static string Resolve(string key, string fallback)
    {
        var localized = key.GetLocalized();

        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
