using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.ViewModels;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Core.Services;

/// <summary>
/// MOD-003's proof that a load which throws leaves the screen usable and the process alive (FR-030, FR-032), and
/// that the six New Request steps load through the member navigation waits for rather than through an un-awaited
/// one (FR-031).
/// </summary>
/// <remarks>
/// <b>Why the containment is asserted here and not through the frame.</b> The old failure mode killed the process
/// from inside a frame callback, and a frame cannot be built off a UI thread, so the suite could never have seen
/// it. The part that decides whether the exception escapes is plain code,
/// <see cref="PageNavigationLifecycle.NotifyNavigatedToAsync"/>, and what this drives is that: a load that throws,
/// a load that throws synchronously through the default member, and a navigation that follows a failure and still
/// works. The navigation service calls exactly this, and never rethrows what it hands back.
/// </remarks>
[TestClass]
public sealed class NavigationLoadFailureTests
{
    /// <summary>The six steps that used to start their load from an <c>async void</c> navigation member.</summary>
    private static readonly string[] s_convertedSteps =
    [
        "NewRequestComponentViewModel.cs",
        "NewRequestDieViewModel.cs",
        "NewRequestHopperViewModel.cs",
        "NewRequestItemViewModel.cs",
        "NewRequestJobTypeViewModel.cs",
        "NewRequestWorkCenterViewModel.cs",
    ];

    [TestMethod]
    public async Task Audit_NavigationLoadFailureTests_ALoadThatThrows_IsContainedAndTheScreenStaysUsable()
    {
        var page = new FailingPage(new FailingViewModel());
        var failures = new List<Exception>();

        // The assertion that matters is that this returns at all: anything escaping here terminates the process
        // from inside the navigation, which is what FR-032 forbids.
        await PageNavigationLifecycle.NotifyNavigatedToAsync(page, "parameter", (_, ex) => failures.Add(ex));

        Assert.AreEqual(1, failures.Count, "the failure was not reported once, so nothing would be logged");
        Assert.IsNotNull(page.ViewModel, "the page was torn down when its load failed, so the person has nothing to retry from");
        Assert.IsTrue(page.ViewModel.Attempted, "the load never ran, so this proves nothing about a failing load");
    }

    [TestMethod]
    public async Task Audit_NavigationLoadFailureTests_ALoadThatThrowsSynchronously_IsContainedTheSameWay()
    {
        var page = new SynchronouslyFailingPage(new SynchronouslyFailingViewModel());
        var failures = new List<Exception>();

        await PageNavigationLifecycle.NotifyNavigatedToAsync(page, "parameter", (_, ex) => failures.Add(ex));

        Assert.AreEqual(
            1,
            failures.Count,
            "a synchronous throw from the member the default form calls escaped the navigation");
    }

    [TestMethod]
    public async Task Audit_NavigationLoadFailureTests_AFailureOnOneScreen_DoesNotStopTheNextNavigation()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new List<Exception>());
        services.AddTransient<FailingViewModel>();
        services.AddTransient<FailingPage>();
        services.AddTransient<RecordingViewModel>();
        services.AddTransient<RecordingPage>();

        await using var provider = services.BuildServiceProvider();
        var failures = provider.GetRequiredService<List<Exception>>();

        var failing = (FailingPage)provider.GetRequiredService(typeof(FailingPage));
        await PageNavigationLifecycle.NotifyNavigatedToAsync(failing, null, (_, ex) => failures.Add(ex));

        var next = (RecordingPage)provider.GetRequiredService(typeof(RecordingPage));
        await PageNavigationLifecycle.NotifyNavigatedToAsync(next, "second", (_, ex) => failures.Add(ex));

        Assert.AreEqual(1, failures.Count, "the second screen reported a failure of its own");
        Assert.AreEqual("second", next.ViewModel!.ReceivedParameter, "the navigation after a failure did not reach its page");
    }

    [TestMethod]
    public void Audit_NavigationLoadFailureTests_TheSixNewRequestSteps_LoadThroughTheAwaitableMember()
    {
        var repositoryRoot = RepositoryPatternScan.FindRepositoryRoot();

        foreach (var step in s_convertedSteps)
        {
            var source = File.ReadAllText(Path.Combine(
                repositoryRoot,
                "MTM_Waitlist.Waitlist.NewRequest",
                "ViewModels",
                step));

            StringAssert.Contains(
                source,
                "public async Task OnNavigatedToAsync(object parameter)",
                $"{step} does not load through the member navigation awaits, so nothing makes it finish before the "
                    + "screen is reported ready");

            Assert.IsFalse(
                source.Contains("async void OnNavigatedTo(", StringComparison.Ordinal),
                $"{step} still starts its load from an un-awaited navigation member");
        }
    }

    /// <summary>A page-shaped object, which is all the lifecycle needs to find a view model.</summary>
    private sealed class FailingPage(FailingViewModel viewModel)
    {
        /// <summary>The view model the container supplied.</summary>
        public FailingViewModel ViewModel { get; } = viewModel;
    }

    /// <summary>A view model whose awaitable load throws.</summary>
    private sealed class FailingViewModel : INavigationAware
    {
        /// <summary>Whether the load was reached at all.</summary>
        public bool Attempted { get; private set; }

        public Task OnNavigatedToAsync(object parameter)
        {
            Attempted = true;
            throw new InvalidOperationException("the store refused the read");
        }

        public void OnNavigatedFrom()
        {
        }
    }

    /// <summary>A page whose view model throws from the synchronous member the default form calls.</summary>
    private sealed class SynchronouslyFailingPage(SynchronouslyFailingViewModel viewModel)
    {
        /// <summary>The view model the container supplied.</summary>
        public SynchronouslyFailingViewModel ViewModel { get; } = viewModel;
    }

    /// <summary>A view model that implements the synchronous member only, and throws from it.</summary>
    private sealed class SynchronouslyFailingViewModel : INavigationAware
    {
        public void OnNavigatedTo(object parameter) =>
            throw new InvalidOperationException("the screen failed while it was being set up");

        public void OnNavigatedFrom()
        {
        }
    }

    /// <summary>A page-shaped object whose load succeeds.</summary>
    private sealed class RecordingPage(RecordingViewModel viewModel)
    {
        /// <summary>The view model the container supplied.</summary>
        public RecordingViewModel ViewModel { get; } = viewModel;
    }

    /// <summary>A view model that records the parameter it was handed.</summary>
    private sealed class RecordingViewModel : INavigationAware
    {
        /// <summary>The parameter the navigation handed over.</summary>
        public object? ReceivedParameter { get; private set; }

        public Task OnNavigatedToAsync(object parameter)
        {
            ReceivedParameter = parameter;
            return Task.CompletedTask;
        }

        public void OnNavigatedFrom()
        {
        }
    }
}
