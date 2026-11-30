using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// Which plant system a request's part numbers are looked up in.
/// </summary>
/// <remarks>
/// <para>
/// The item step asks this first, because the two systems hold different parts: Infor Visual is the plant's part
/// master, and the WIP application's own store holds what the floor is carrying. A requester who works from the floor
/// looks the number up where they know it, and the part step then searches only that system rather than offering a
/// number from the other one that happens to read the same.
/// </para>
/// <para>
/// It is a choice about <b>where to look</b>, never about what the part is: the kind of part a number names is read
/// from the plant's own classification of it (<c>waitlist_part_classifications</c>), not from the card the requester
/// clicked.
/// </para>
/// </remarks>
public enum GenericRequestPartSystem
{
    /// <summary>Infor Visual — the plant's part master.</summary>
    Visual,

    /// <summary>The WIP application's store, which is what the floor is carrying.</summary>
    Wip,
}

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
