using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Startup.Models;
using MTM_Waitlist.Module_Startup.Services;
using MTM_Waitlist.Module_Startup.ViewModels;

namespace MTM_Waitlist.Tests.Module_Startup.Services;

/// <summary>
/// What the connection page does with an answer, and what it refuses to accept as one.
/// </summary>
/// <remarks>
/// Both cases here come from defects found while using the page on 2026-11-30: a half-filled form was accepted as
/// though it were answered, and a login supplied after the launch had already settled the Infor Visual verdict left
/// the application saying "cached data in use" until it was restarted.
/// </remarks>
[TestClass]
public sealed class ConnectionSetupViewModelTests
{
    [TestMethod]
    public async Task Service_ConnectionSetupViewModelTests_ASuppliedVisualLogin_ReSettlesTheVerdictInThisRun()
    {
        var primer = new RecordingPrimer();
        var model = Model(primer, "VISUAL", "SHOP2", "SHOP");

        Assert.IsTrue(await model.ProveAndSaveAsync(CancellationToken.None));

        Assert.AreEqual(
            1,
            primer.Refreshes,
            "the verdict was settled before any login existed, so it still says cached until it is asked again");
    }

    [TestMethod]
    public async Task Service_ConnectionSetupViewModelTests_NoVisualLogin_LeavesTheVerdictAlone()
    {
        var primer = new RecordingPrimer();
        var model = Model(primer, string.Empty, string.Empty, string.Empty);
        model.InforVisualNotUsed = true;

        Assert.IsTrue(await model.ProveAndSaveAsync(CancellationToken.None));

        Assert.AreEqual(0, primer.Refreshes, "nothing about Infor Visual changed, so there is nothing to re-settle");
    }

    [TestMethod]
    public async Task Service_ConnectionSetupViewModelTests_BlankVisualDetails_AreRefusedRatherThanSaved()
    {
        var primer = new RecordingPrimer();
        var model = Model(primer, string.Empty, string.Empty, string.Empty);

        Assert.IsFalse(await model.ProveAndSaveAsync(CancellationToken.None));
        Assert.IsTrue(model.IsStatusAFailure);
        StringAssert.Contains(model.StatusMessage, "Infor Visual", "the refusal names what is missing");
        Assert.AreEqual(0, primer.Refreshes);
    }

    private static ConnectionSetupViewModel Model(
        IVisualVerdictPrimer primer,
        string visualServer,
        string visualUser,
        string visualPassword) => new(new AlwaysReachableProbe(), new InMemoryStore(), primer)
        {
            MySqlServer = "172.16.1.104",
            MySqlPort = "3306",
            MySqlUser = "root",
            MySqlPassword = "secret",
            VisualServer = visualServer,
            VisualUser = visualUser,
            VisualPassword = visualPassword
        };

    /// <summary>A probe that answers as though both systems replied.</summary>
    private sealed class AlwaysReachableProbe : IConnectionProbe
    {
        public Task<ConnectionProbeResult> ProbeRecordsStoreAsync(ConnectionProfile profile, CancellationToken cancellationToken) =>
            Task.FromResult(ConnectionProbeResult.Success("The records store answered."));

        public Task<ConnectionProbeResult> ProbeInforVisualAsync(ConnectionProfile profile, CancellationToken cancellationToken) =>
            Task.FromResult(ConnectionProbeResult.Success("Infor Visual answered."));
    }

    /// <summary>A store that keeps the last profile in memory and writes nothing.</summary>
    private sealed class InMemoryStore : IConnectionProfileStore
    {
        private ConnectionProfile? _profile;

        public bool HasStoredProfile => _profile is not null;

        public ConnectionProfile? Load() => _profile;

        public void Save(ConnectionProfile profile) => _profile = profile;

        public bool ApplyStoredProfile() => false;

        public void Clear() => _profile = null;
    }

    /// <summary>Counts how often the verdict was asked to be re-probed.</summary>
    private sealed class RecordingPrimer : IVisualVerdictPrimer
    {
        public int Refreshes { get; private set; }

        public Task PrimeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RefreshAsync(CancellationToken cancellationToken = default)
        {
            Refreshes++;

            return Task.CompletedTask;
        }
    }
}
