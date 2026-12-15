using Microsoft.UI.Xaml.Controls;

namespace MTM_Waitlist.Module_Core.Contracts.Services;

public interface INavigationService
{
    /// <summary>Raised once a navigation has finished and the page now on screen has finished loading.</summary>
    event NavigationCompletedEventHandler Navigated;

    bool CanGoBack
    {
        get;
    }

    Frame? Frame
    {
        get; set;
    }

    bool NavigateTo(string pageKey, object? parameter = null, bool clearNavigation = false);

    /// <summary>
    /// Returns to <paramref name="pageKey"/> as a Back navigation: the page currently on screen is not recorded
    /// as a page to go back to. The default falls back to an ordinary navigation for hosts without history.
    /// </summary>
    bool NavigateBackTo(string pageKey, object? parameter = null) => NavigateTo(pageKey, parameter);

    bool GoBack();

    void SetListDataItemForNextConnectedAnimation(object item);
}
