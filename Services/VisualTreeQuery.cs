using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MTM_Waitlist.Services;

/// <summary>
/// Walks the visual tree for the element or the card a gesture landed on.
/// </summary>
/// <remarks>
/// A gesture arrives from the deepest element under the pointer, which is the text or the picture inside a card rather
/// than the card itself. Finding the card, or the button a gesture belongs to, is a question about the visual tree and
/// nothing else, so it lives here rather than in a page's code-behind.
/// </remarks>
internal static class VisualTreeQuery
{
    /// <summary>Finds the nearest ancestor of one type, so a control inside a card can claim its own gesture.</summary>
    /// <typeparam name="T">The ancestor type to look for.</typeparam>
    /// <param name="source">The element the gesture landed on.</param>
    /// <returns>The nearest ancestor of that type, or null when there is none.</returns>
    public static T? FindAncestor<T>(DependencyObject? source)
        where T : DependencyObject
    {
        while (source is not null)
        {
            if (source is T match)
            {
                return match;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    /// <summary>
    /// Finds the item the card a gesture landed on was drawn from.
    /// </summary>
    /// <typeparam name="TItem">The item type the card holds.</typeparam>
    /// <param name="source">The element the gesture landed on.</param>
    /// <returns>The item behind the card, or null when the gesture did not land in one.</returns>
    public static TItem? FindCardItem<TItem>(DependencyObject? source)
        where TItem : class
    {
        while (source is not null)
        {
            if (source is GridViewItem { Content: TItem item })
            {
                return item;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    /// <summary>
    /// Finds the first descendant of one type, for a templated element that carries no name a page can read.
    /// </summary>
    /// <typeparam name="T">The descendant type to look for.</typeparam>
    /// <param name="root">The element to search beneath.</param>
    /// <returns>The first descendant of that type, in tree order, or null when there is none.</returns>
    public static T? FindFirstDescendant<T>(DependencyObject? root)
        where T : DependencyObject
    {
        if (root is null)
        {
            return null;
        }

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);

            if (child is T match)
            {
                return match;
            }

            if (FindFirstDescendant<T>(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the row of a list a gesture landed on, the way <see cref="FindCardItem{TItem}"/> finds a card's item.
    /// </summary>
    /// <typeparam name="TItem">The item type the row holds.</typeparam>
    /// <param name="source">The element the gesture landed on.</param>
    /// <returns>The item behind the row, or null when the gesture did not land in one.</returns>
    public static TItem? FindListItem<TItem>(DependencyObject? source)
        where TItem : class
    {
        while (source is not null)
        {
            if (source is ListViewItem { Content: TItem item })
            {
                return item;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }
}
