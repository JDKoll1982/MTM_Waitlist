namespace MTM_Waitlist.Module_Core.Contracts.Services;

/// <summary>
/// What a finished navigation reports: the page now on screen, the parameter it was handed, and whether Back
/// is what took us there.
/// </summary>
/// <remarks>
/// The platform's own <c>NavigationEventArgs</c> is raised by <c>Frame.Navigate</c> and cannot be constructed, and
/// the navigation service shows a page by assigning it to the frame's content so the container can build it. This
/// carries the values the notification's subscribers read from the platform type, so the notification still
/// reaches them.
/// </remarks>
public sealed class NavigationCompletedEventArgs : EventArgs
{
    /// <summary>The page type that is now on screen.</summary>
    public required Type SourcePageType { get; init; }

    /// <summary>The parameter the page was navigated to with, if any.</summary>
    public object? Parameter { get; init; }

    /// <summary>Whether this navigation went back to a page the session had already shown.</summary>
    public bool IsBackNavigation { get; init; }
}
