using MTM_Waitlist.Module_Core.Contracts.ViewModels;

namespace MTM_Waitlist.Module_Core.Services;

/// <summary>
/// The half of a navigation that runs on the page rather than on the frame: find the page's view model, tell the
/// page it has been left, and wait for the page it arrived at to finish loading.
/// </summary>
/// <remarks>
/// It is separate from <see cref="NavigationService"/> so it can be exercised without a window. A frame cannot be
/// created off a UI thread, so nothing in the service that needs one can be tested; this takes the page as an
/// object, which is what lets a test prove that a parameter reaches the page and that a load which throws is
/// contained rather than taking the process with it (FR-030, FR-032).
/// </remarks>
internal static class PageNavigationLifecycle
{
    /// <summary>
    /// The view model a page declares, which every page in this application exposes as a <c>ViewModel</c>
    /// property.
    /// </summary>
    /// <param name="pageContent">The page, or null when the frame shows nothing yet.</param>
    /// <returns>The view model, or null when the page declares none.</returns>
    public static object? ViewModelOf(object? pageContent) =>
        pageContent?.GetType().GetProperty("ViewModel")?.GetValue(pageContent, null);

    /// <summary>
    /// Tells the page being left that it is being left, so it can stop listening to what it was listening to.
    /// </summary>
    /// <param name="pageContent">The page that is no longer on screen.</param>
    public static void NotifyNavigatedFrom(object? pageContent)
    {
        if (ViewModelOf(pageContent) is INavigationAware navigationAware)
        {
            navigationAware.OnNavigatedFrom();
        }
    }

    /// <summary>
    /// Hands the parameter to the page now on screen and waits for its load to finish.
    /// </summary>
    /// <param name="pageContent">The page that is now on screen.</param>
    /// <param name="parameter">The parameter the page was navigated to with.</param>
    /// <param name="onFailure">What to do with a load that throws, which is to record it and leave the screen up.</param>
    /// <returns>A task that completes when the page has finished loading, or has failed to.</returns>
    public static async Task NotifyNavigatedToAsync(
        object? pageContent,
        object? parameter,
        Action<object?, Exception> onFailure)
    {
        if (ViewModelOf(pageContent) is not INavigationAware navigationAware)
        {
            return;
        }

        try
        {
            // A page that needs a parameter checks the type it reaches for, which is null-safe, so a navigation
            // with no parameter is a supported case rather than a fault.
            await navigationAware.OnNavigatedToAsync(parameter!);
        }
        catch (Exception ex)
        {
            // A screen whose load failed is still a screen: the person can read it, retry, and go back. Letting
            // this escape terminates the process from inside a frame callback, which is what FR-032 forbids.
            onFailure(pageContent, ex);
        }
    }
}
