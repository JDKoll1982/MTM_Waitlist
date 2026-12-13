using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Mock.ViewModels;

namespace MTM_Waitlist.Tests.Module_Mock.ViewModels;

/// <summary>
/// The shell's cached-data notice opens while the source is unreachable, may be closed by the person, and closes
/// itself ten seconds later (owner decision 2026-12-12). Closing it never claims the data is live: the next time the
/// source drops, the notice opens again.
/// </summary>
[TestClass]
public sealed class ReadStatusIndicatorViewModelTests
{
    [TestMethod]
    public void ViewModel_ReadStatusIndicatorViewModelTests_CachedData_OpensTheNotice()
    {
        var provider = new FakeStatusProvider();
        var viewModel = CreateViewModel(provider, TimeSpan.FromMinutes(5));

        provider.Publish(Cached());

        Assert.IsTrue(viewModel.IsCachedDataInUse, "cached data is in use, whether or not the notice is on screen");
        Assert.IsTrue(viewModel.IsNoticeOpen, "the notice must stand while cached data is served");
    }

    [TestMethod]
    public void ViewModel_ReadStatusIndicatorViewModelTests_Dismiss_KeepsTheNoticeClosedForTheSameOutage()
    {
        var provider = new FakeStatusProvider();
        var viewModel = CreateViewModel(provider, TimeSpan.FromMinutes(5));
        provider.Publish(Cached());

        viewModel.Dismiss();

        Assert.IsFalse(viewModel.IsNoticeOpen);
        Assert.IsTrue(viewModel.IsCachedDataInUse, "closing the notice does not mean the data is live");

        provider.Publish(Cached());

        Assert.IsFalse(viewModel.IsNoticeOpen, "a later snapshot in the same outage must not reopen a closed notice");
    }

    [TestMethod]
    public void ViewModel_ReadStatusIndicatorViewModelTests_LiveThenCachedAgain_ReopensTheNotice()
    {
        var provider = new FakeStatusProvider();
        var viewModel = CreateViewModel(provider, TimeSpan.FromMinutes(5));

        provider.Publish(Cached());
        viewModel.Dismiss();
        provider.Publish(new ReadStatusSnapshot { Status = VisualReadStatus.Live });
        provider.Publish(Cached());

        Assert.IsTrue(viewModel.IsNoticeOpen, "a second outage is a new statement, so the notice opens again");
    }

    [TestMethod]
    public void ViewModel_ReadStatusIndicatorViewModelTests_ReturningToLive_ClosesTheNoticeAndClearsTheStatement()
    {
        var provider = new FakeStatusProvider();
        var viewModel = CreateViewModel(provider, TimeSpan.FromMinutes(5));
        provider.Publish(Cached());

        provider.Publish(new ReadStatusSnapshot { Status = VisualReadStatus.Live });

        Assert.IsFalse(viewModel.IsNoticeOpen);
        Assert.AreEqual(string.Empty, viewModel.Message);
    }

    [TestMethod]
    public async Task ViewModel_ReadStatusIndicatorViewModelTests_AutoClose_TakesTheNoticeOffScreenAfterItsDelay()
    {
        var provider = new FakeStatusProvider();
        var viewModel = CreateViewModel(provider, TimeSpan.FromMilliseconds(50));
        provider.Publish(Cached());

        await WaitUntilAsync(() => !viewModel.IsNoticeOpen);

        Assert.IsTrue(viewModel.IsCachedDataInUse, "the notice closing itself does not mean the data is live");
    }

    [TestMethod]
    public async Task ViewModel_ReadStatusIndicatorViewModelTests_Detach_StopsTheAutoClose()
    {
        var provider = new FakeStatusProvider();
        var viewModel = CreateViewModel(provider, TimeSpan.FromMilliseconds(50));
        provider.Publish(Cached());

        viewModel.Detach();
        await Task.Delay(250);

        Assert.IsTrue(viewModel.IsNoticeOpen, "a control that has left the screen must not be changed by its own timer");
    }

    private static ReadStatusIndicatorViewModel CreateViewModel(IReadStatusProvider provider, TimeSpan autoCloseAfter)
    {
        var viewModel = new ReadStatusIndicatorViewModel(provider, work => work(), autoCloseAfter);
        viewModel.Attach();
        return viewModel;
    }

    private static ReadStatusSnapshot Cached() => new()
    {
        Status = VisualReadStatus.Cached,
        CachedDataAgeUtc = TimeSpan.FromHours(7),
    };

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        Assert.IsTrue(condition(), "the expected state was not reached in time.");
    }

    private sealed class FakeStatusProvider : IReadStatusProvider
    {
        public ReadStatusSnapshot Current { get; private set; } = new() { Status = VisualReadStatus.Unknown };

        public event EventHandler<ReadStatusSnapshot>? Changed;

        public void Publish(ReadStatusSnapshot snapshot)
        {
            Current = snapshot;
            Changed?.Invoke(this, snapshot);
        }
    }
}
