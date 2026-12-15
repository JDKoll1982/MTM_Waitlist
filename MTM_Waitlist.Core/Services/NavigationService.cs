using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

using CommunityToolkit.WinUI.Animations;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;

namespace MTM_Waitlist.Module_Core.Services;

/// <summary>
/// Shows a page in the shell's frame and tells it what it was navigated to with.
/// </summary>
/// <remarks>
/// <para>
/// <b>The page comes from the container, not from the frame.</b> <c>Frame.Navigate</c> activates a page through
/// its XAML type and cannot pass a constructor argument, which is why a library-hosted screen used to reach
/// through a static locator for its view model. Resolving the page from the container and assigning it to the
/// frame's content is the one path that gives every screen its dependencies by constructor, including the ones
/// that live in a library that may not reference the application (FR-029).
/// </para>
/// <para>
/// <b>What content assignment does not do, this does.</b> A frame records a back-stack entry and raises its own
/// <c>Navigated</c> event when it activates a page; assigning content does neither. So the history is kept here
/// deliberately (<see cref="NavigationHistory"/>), and the notification is raised here once the page on screen has
/// finished loading, which is also what makes it mean "the data is there" (FR-030).
/// </para>
/// </remarks>
public class NavigationService : INavigationService
{
    private readonly IPageService _pageService;
    private readonly IPageTransitionService _pageTransitionService;
    private readonly IAppWindowProvider _appWindowProvider;
    private readonly IServiceProvider _services;
    private readonly NavigationHistory _history = new();
    private object? _lastParameterUsed;
    private NavigationEntry? _current;
    private Frame? _frame;

    /// <summary>Raised once a navigation has finished and the page now on screen has finished loading.</summary>
    public event NavigationCompletedEventHandler? Navigated;

    public Frame? Frame
    {
        get
        {
            if (_frame == null)
            {
                _frame = _appWindowProvider.MainWindow.Content as Frame;
            }

            return _frame;
        }

        set => _frame = value;
    }

    public bool CanGoBack => _history.CanGoBack;

    public NavigationService(
        IPageService pageService,
        IPageTransitionService pageTransitionService,
        IAppWindowProvider appWindowProvider,
        IServiceProvider services)
    {
        _pageService = pageService;
        _pageTransitionService = pageTransitionService;
        _appWindowProvider = appWindowProvider;
        _services = services;
    }

    public bool GoBack()
    {
        if (_frame == null || !_history.TryPop(out var entry))
        {
            return false;
        }

        ShowPage(
            entry.PageType,
            entry.Parameter,
            clearNavigation: false,
            isBackNavigation: true,
            _pageTransitionService.GetForBackNavigation());

        return true;
    }

    public bool NavigateBackTo(string pageKey, object? parameter = null)
    {
        if (string.IsNullOrWhiteSpace(pageKey))
        {
            AppLog.Error("NavigationService", new InvalidOperationException("NavigateBackTo called with null or empty pageKey."), "NavigateBackTo called with null or empty pageKey.");
            return false;
        }

        if (_frame == null)
        {
            return false;
        }

        var pageType = _pageService.GetPageType(pageKey);
        if (_frame.Content?.GetType() == pageType)
        {
            return true;
        }

        var navigationParameter = _history.TryTakeFromPage(pageType, out var entry)
            ? parameter ?? entry.Parameter
            : parameter;

        ShowPage(
            pageType,
            navigationParameter,
            clearNavigation: false,
            isBackNavigation: true,
            _pageTransitionService.GetForBackNavigation());

        return true;
    }

    public bool NavigateTo(string pageKey, object? parameter = null, bool clearNavigation = false)
    {
        if (string.IsNullOrWhiteSpace(pageKey))
        {
            AppLog.Error("NavigationService", new InvalidOperationException("NavigateTo called with null or empty pageKey."), "NavigateTo called with null or empty pageKey.");
            return false;
        }

        if (_frame == null)
        {
            AppLog.Error("NavigationService", new InvalidOperationException("Navigation frame is not initialized. Ensure ShellPage has set NavigationService.Frame."), "Navigation frame is not initialized. Ensure ShellPage has set NavigationService.Frame.");
            return false;
        }

        var pageType = _pageService.GetPageType(pageKey);

        // Only navigate if the page type changed or parameters changed
        if (_frame.Content?.GetType() != pageType || (parameter != null && !parameter.Equals(_lastParameterUsed)))
        {
            ShowPage(
                pageType,
                parameter,
                clearNavigation,
                isBackNavigation: false,
                _pageTransitionService.GetForNavigation(parameter, clearNavigation));

            return true;
        }

        // Frame already shows the correct page - return success
        AppLog.Info("NavigationService", $"Frame already showing {pageType?.Name}; no navigation needed.");
        return true;
    }

    /// <summary>
    /// Puts one page on screen: builds it in the container, records where we came from, and runs its arrival and
    /// the previous page's departure.
    /// </summary>
    /// <param name="pageType">The page type to build.</param>
    /// <param name="parameter">The parameter to hand the page.</param>
    /// <param name="clearNavigation">Whether this navigation starts the flow afresh, forgetting what came before.</param>
    /// <param name="isBackNavigation">Whether Back is what brought us here.</param>
    /// <param name="transition">The transition to play as the content changes.</param>
    private void ShowPage(
        Type pageType,
        object? parameter,
        bool clearNavigation,
        bool isBackNavigation,
        NavigationTransitionInfo transition)
    {
        if (_frame == null)
        {
            return;
        }

        if (clearNavigation)
        {
            _history.Clear();
        }
        else if (!isBackNavigation && _current is { } leaving)
        {
            _history.Push(leaving);
        }

        var leavingContent = _frame.Content;
        var arrivingPage = _services.GetRequiredService(pageType);

        _lastParameterUsed = parameter;
        _current = new NavigationEntry(pageType, parameter);

        // A navigation transition is played by the content control whose content changes, which is now this
        // frame: the platform calls it from Frame.Navigate, and content assignment has to ask for it.
        _frame.ContentTransitions = new TransitionCollection
        {
            new NavigationThemeTransition { DefaultNavigationTransitionInfo = transition },
        };
        _frame.Content = arrivingPage;

        // The page's arrival is awaited, so the notification below reports a loaded screen rather than a blank
        // one. The load's failure is contained rather than escaping into the frame, and the departure after it.
        _ = CompleteNavigationAsync(leavingContent, arrivingPage, pageType, parameter, isBackNavigation);
    }

    private async Task CompleteNavigationAsync(
        object? leavingContent,
        object? arrivingPage,
        Type pageType,
        object? parameter,
        bool isBackNavigation)
    {
        PageNavigationLifecycle.NotifyNavigatedFrom(leavingContent);

        await PageNavigationLifecycle.NotifyNavigatedToAsync(arrivingPage, parameter, LogLoadFailure);

        Navigated?.Invoke(
            _frame!,
            new NavigationCompletedEventArgs
            {
                SourcePageType = pageType,
                Parameter = parameter,
                IsBackNavigation = isBackNavigation,
            });
    }

    private static void LogLoadFailure(object? pageContent, Exception exception)
    {
        var targetPage = pageContent?.GetType().FullName ?? "<unknown-page>";
        AppLog.Error(
            "NavigationService",
            exception,
            $"OnNavigatedTo failed for page '{targetPage}'. The screen stays up so the person can retry or go back.");
    }

    public void SetListDataItemForNextConnectedAnimation(object item)
    {
        // The connected animation is an enhancement: a host with no frame yet has nothing to animate from, which
        // is not a fault, and the toolkit's 8.x call requires a frame rather than tolerating the absence.
        if (Frame is { } frame)
        {
            frame.SetListDataItemForNextConnectedAnimation(item);
        }
    }
}
