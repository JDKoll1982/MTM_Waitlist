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

    bool GoBack();

    void SetListDataItemForNextConnectedAnimation(object item);
}
