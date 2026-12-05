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
