namespace MTM_Waitlist.Module_Core.Contracts.ViewModels;

/// <summary>
/// A view model that wants to know when its page is arrived at and left.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="OnNavigatedToAsync"/> is the member navigation waits for: a screen that has to read a store
/// overrides it and the navigation service reports the navigation complete only after it returns, so the data is
/// on screen when the screen is ready (FR-030, FR-031).
/// </para>
/// <para>
/// Both members carry a default implementation, which is what keeps this an additive change. A view model that
/// does its work synchronously goes on overriding <see cref="OnNavigatedTo"/> and is reached through the default
/// asynchronous form; a view model that loads asynchronously overrides the asynchronous form and needs nothing
/// else. Neither kind has to be touched for the other to exist.
/// </para>
/// </remarks>
public interface INavigationAware
{
    /// <summary>
    /// Called with the parameter the page was navigated to with.
    /// </summary>
    /// <param name="parameter">The navigation parameter, which may be null.</param>
    void OnNavigatedTo(object parameter)
    {
        // A view model that loads asynchronously overrides OnNavigatedToAsync instead.
    }

    /// <summary>
    /// Called with the parameter the page was navigated to with, and awaited before the navigation is reported
    /// complete.
    /// </summary>
    /// <param name="parameter">The navigation parameter, which may be null.</param>
    /// <returns>A task that completes when the screen has finished loading.</returns>
    Task OnNavigatedToAsync(object parameter)
    {
        OnNavigatedTo(parameter);
        return Task.CompletedTask;
    }

    /// <summary>Called when the page is being left, so the view model can stop listening.</summary>
    void OnNavigatedFrom();
}
