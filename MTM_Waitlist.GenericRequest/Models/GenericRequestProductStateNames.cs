using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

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
