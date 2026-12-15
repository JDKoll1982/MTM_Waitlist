namespace MTM_Waitlist.Module_Core.Services;

/// <summary>
/// The history the navigation service keeps for itself, so Back returns to the page the person came from.
/// </summary>
/// <remarks>
/// <c>Frame.Navigate</c> records an entry for every page it activates, and the navigation service cannot use it:
/// a page has to be built by the container so it can be given its view model by constructor, which means the
/// page is assigned to the frame's content instead of navigated to. Content assignment records nothing, so the
/// same information is kept here deliberately rather than left to a frame that no longer sees the navigation.
/// </remarks>
internal sealed class NavigationHistory
{
    private readonly List<NavigationEntry> _entries = [];

    /// <summary>How many pages Back can return to.</summary>
    public int Count => _entries.Count;

    /// <summary>Whether any page is behind the one on screen.</summary>
    public bool CanGoBack => _entries.Count > 0;

    /// <summary>Remembers the page a navigation is leaving.</summary>
    /// <param name="entry">The page type and the parameter it was shown with.</param>
    public void Push(NavigationEntry entry) => _entries.Add(entry);

    /// <summary>Takes the most recent page off the history, if the history holds one.</summary>
    /// <param name="entry">The page to return to.</param>
    /// <returns>True when a page was there to return to.</returns>
    public bool TryPop(out NavigationEntry entry)
    {
        if (_entries.Count == 0)
        {
            entry = default;
            return false;
        }

        entry = _entries[^1];
        _entries.RemoveAt(_entries.Count - 1);
        return true;
    }

    /// <summary>
    /// Takes the most recent entry for <paramref name="pageType"/> and discards any entries after it, so a
    /// deterministic Back never returns to a page the person has already left behind.
    /// </summary>
    public bool TryTakeFromPage(Type pageType, out NavigationEntry entry)
    {
        for (var index = _entries.Count - 1; index >= 0; index--)
        {
            if (_entries[index].PageType == pageType)
            {
                entry = _entries[index];
                _entries.RemoveRange(index, _entries.Count - index);
                return true;
            }
        }

        entry = default;
        return false;
    }

    /// <summary>Forgets every page behind the one on screen, which is what a fresh start of the flow means.</summary>
    public void Clear() => _entries.Clear();
}
