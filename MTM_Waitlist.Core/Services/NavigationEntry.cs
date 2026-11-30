namespace MTM_Waitlist.Module_Core.Services;

/// <summary>One page the navigation history remembers: what to show again and with which parameter.</summary>
/// <param name="PageType">The page type to resolve from the container when Back returns to it.</param>
/// <param name="Parameter">The parameter the page was originally shown with.</param>
internal readonly record struct NavigationEntry(Type PageType, object? Parameter);
