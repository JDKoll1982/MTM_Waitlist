using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>The words the item step's cards print for each system, in the one place that decides them.</summary>
public static class GenericRequestPartSystemNames
{
    /// <summary>The system's name as a card prints it, e.g. <c>VISUAL</c> or <c>WIP App</c>.</summary>
    /// <remarks>
    /// Resolved through the resource mechanism with the approved wording as the fallback, so a missing entry shows
    /// the words rather than a bare resource key.
    /// </remarks>
    public static string CardNameOf(GenericRequestPartSystem system) => system switch
    {
        GenericRequestPartSystem.Visual => Resolve("GenericRequest_Item_Card_System_Visual.Text", "VISUAL"),
        GenericRequestPartSystem.Wip => Resolve("GenericRequest_Item_Card_System_Wip.Text", "WIP App"),
        _ => throw new ArgumentOutOfRangeException(nameof(system), system, "That system has no card name."),
    };

    /// <summary>One resource's text, with the approved wording as the fallback.</summary>
    private static string Resolve(string key, string fallback)
    {
        var localized = key.GetLocalized();

        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
