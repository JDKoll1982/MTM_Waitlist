using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Mock.Services;

namespace MTM_Waitlist.Tests.Module_Mock;

/// <summary>
/// The probe owner's two ways of asking: settling a verdict that does not exist, and re-probing one that does.
/// </summary>
/// <remarks>
/// The second is what a connection supplied during a run depends on. The process settles "cached" at startup when
/// there is no Infor Visual login it can reach with; supplying one changes nothing on its own, so the application
/// kept saying "cached data in use" until it was restarted (reported 2026-11-30).
/// </remarks>
[TestClass]
public sealed class VisualReachabilityProbeHostTests
{
    [TestMethod]
    public async Task Service_VisualReachabilityProbeHostTests_Refresh_ProbesAgainAndReturnsToLive()
    {
        // Two failures settle the verdict as cached, exactly as an unconfigured machine does at startup.
        var detector = new VisualReachabilityDetector(new FakeVisualConnectivityProbe(false, false, true, true));
        var host = new VisualReachabilityProbeHost(detector);

        await host.PrimeAsync();

        Assert.AreEqual(VisualReadStatus.Cached, detector.Current, "the machine was not configured, so it is cached");

        await host.RefreshAsync();

        Assert.AreEqual(
            VisualReadStatus.Live,
            detector.Current,
            "a login supplied during the run must correct the verdict without a restart");
    }

    [TestMethod]
    public async Task Service_VisualReachabilityProbeHostTests_Prime_LeavesASettledVerdictAlone()
    {
        // Priming exists to settle a verdict that does not exist yet, so it stops as soon as one does. That is why
        // refreshing needs its own call rather than a second prime.
        var detector = new VisualReachabilityDetector(new FakeVisualConnectivityProbe(false, false, true));
        var host = new VisualReachabilityProbeHost(detector);

        await host.PrimeAsync();
        await host.PrimeAsync();

        Assert.AreEqual(
            VisualReadStatus.Cached,
            detector.Current,
            "a second prime must not re-open a verdict that is already settled");
    }

    [TestMethod]
    public async Task Service_VisualReachabilityProbeHostTests_Refresh_FromUnknownSettlesTheVerdictToo()
    {
        var detector = new VisualReachabilityDetector(new FakeVisualConnectivityProbe(true));
        var host = new VisualReachabilityProbeHost(detector);

        await host.RefreshAsync();

        Assert.AreEqual(VisualReadStatus.Live, detector.Current);
    }
}
