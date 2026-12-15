using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.ViewModels;
using MTM_Waitlist.Module_Core.Services;

namespace MTM_Waitlist.Tests.Module_Core.Services;

/// <summary>
/// MOD-002's proof: a page is built by the container so it can be handed its view model by constructor, the
/// parameter it was navigated to with reaches that view model, and Back has one remembered entry per navigation.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this is proved at the seam rather than through the real frame.</b> The pages and the frame are WinUI
/// objects that need a UI thread, so a headless suite cannot construct either. What the service does around them
/// is separated into two plain pieces, <see cref="PageNavigationLifecycle"/> (find the view model, hand it the
/// parameter, contain a failed load) and <see cref="NavigationHistory"/> (what Back returns to), and this drives
/// those with the same container the application uses. The rest of the invariant — that every routed page type is
/// registered, and that the service resolves rather than navigates — is read from source in
/// <c>PageActivationAuditTests</c>.
/// </para>
/// </remarks>
[TestClass]
public sealed class NavigationServiceContainerResolutionTests
{
    [TestMethod]
    public async Task Audit_NavigationServiceContainerResolutionTests_AContainerBuiltPage_ReceivesItsViewModelByConstructor()
    {
        var services = new ServiceCollection();

        // A singleton view model makes "the page took the container's instance" a fact rather than a match on
        // shape: a page that built its own would answer with a second object.
        services.AddSingleton<RecordingViewModel>();
        services.AddTransient<RecordingPage>();

        await using var provider = services.BuildServiceProvider();

        var page = (RecordingPage)provider.GetRequiredService(typeof(RecordingPage));

        Assert.IsNotNull(page.ViewModel, "the page was built without a view model");
        Assert.AreSame(
            provider.GetRequiredService<RecordingViewModel>(),
            page.ViewModel,
            "the page built its own view model instead of taking the one the container supplied");
    }

    [TestMethod]
    public async Task Audit_NavigationServiceContainerResolutionTests_AResolvedPage_ReceivesItsNavigationParameter()
    {
        var services = new ServiceCollection();
        services.AddTransient<RecordingViewModel>();
        services.AddTransient<RecordingPage>();

        await using var provider = services.BuildServiceProvider();

        var page = (RecordingPage)provider.GetRequiredService(typeof(RecordingPage));
        var parameter = new object();
        var failures = new List<Exception>();

        await PageNavigationLifecycle.NotifyNavigatedToAsync(page, parameter, (_, ex) => failures.Add(ex));

        Assert.AreEqual(0, failures.Count, "the load reported a failure, so the parameter never arrived");
        Assert.AreSame(parameter, page.ViewModel!.ReceivedParameter, "the page's view model did not receive the navigation parameter");
        Assert.AreEqual(1, page.ViewModel.LoadCount, "the page's load ran more or less than once");
    }

    [TestMethod]
    public void Audit_NavigationServiceContainerResolutionTests_OneBackStackEntryIsRecordedPerNavigation()
    {
        var history = new NavigationHistory();
        var first = new NavigationEntry(typeof(RecordingPage), "first");
        var second = new NavigationEntry(typeof(RecordingPage), "second");

        Assert.IsFalse(history.CanGoBack, "a history that has recorded nothing already offers a page to go back to");

        history.Push(first);
        history.Push(second);

        Assert.AreEqual(2, history.Count, "two navigations did not record two entries");

        Assert.IsTrue(history.TryPop(out var newest));
        Assert.AreEqual(second.Parameter, newest.Parameter, "Back did not return to the most recent page first");

        Assert.IsTrue(history.TryPop(out var oldest));
        Assert.AreEqual(first.Parameter, oldest.Parameter, "Back did not return to the page before that");

        Assert.IsFalse(history.TryPop(out _), "the history offered a third page after two were recorded");
    }

    [TestMethod]
    public void Audit_NavigationServiceContainerResolutionTests_BackNavigationTakesTheMatchingPageFromHistory()
    {
        var history = new NavigationHistory();
        var workCenter = new NavigationEntry(typeof(RecordingPage), "work-center");
        var item = new NavigationEntry(typeof(RecordingPage), "item");
        var details = new NavigationEntry(typeof(RecordingPage), "details");
        history.Push(workCenter);
        history.Push(item);
        history.Push(details);

        Assert.IsTrue(history.TryTakeFromPage(typeof(RecordingPage), out var taken));
        Assert.AreEqual("details", taken.Parameter);
        Assert.AreEqual(2, history.Count, "only the page returned to is removed");
    }

    [TestMethod]
    public void Audit_NavigationServiceContainerResolutionTests_AFlowThatStartsAfresh_ForgetsThePagesBehindIt()
    {
        var history = new NavigationHistory();
        history.Push(new NavigationEntry(typeof(RecordingPage), "left-behind"));

        history.Clear();

        Assert.AreEqual(0, history.Count, "a fresh start of the flow still offers a page to go back to");
        Assert.IsFalse(history.CanGoBack, "a fresh start of the flow still reports that Back is available");
    }

    /// <summary>A page-shaped object, which is all the lifecycle needs to find a view model.</summary>
    private sealed class RecordingPage(RecordingViewModel viewModel)
    {
        /// <summary>The view model the container supplied.</summary>
        public RecordingViewModel ViewModel { get; } = viewModel;
    }

    /// <summary>A view model that records what navigation handed it.</summary>
    private sealed class RecordingViewModel : INavigationAware
    {
        /// <summary>The parameter the navigation handed over.</summary>
        public object? ReceivedParameter { get; private set; }

        /// <summary>How many times the awaitable load has run.</summary>
        public int LoadCount { get; private set; }

        public Task OnNavigatedToAsync(object parameter)
        {
            ReceivedParameter = parameter;
            LoadCount++;
            return Task.CompletedTask;
        }

        public void OnNavigatedFrom()
        {
        }
    }
}
