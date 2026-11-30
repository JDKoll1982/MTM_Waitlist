using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Database_Deployment.Services;

namespace MTM_Waitlist.Tests.Module_Database_Deployment;

/// <summary>
/// Which scripts a database is deployed from. The waitlist store and the cache mirror have different schemas, and
/// sending one application's tree to the other's database is the failure this pins.
/// </summary>
[TestClass]
public sealed class DeploymentScopeTests
{
    private const string Root = @"C:\tool\Database";

    [TestMethod]
    public void Service_DeploymentScopeTests_SqlRootFor_GivesAWaitlistStoreTheWaitlistTree()
    {
        Assert.AreEqual(Root, DeploymentScope.SqlRootFor(Root, "mtm_waitlist"));
        Assert.AreEqual(Root, DeploymentScope.SqlRootFor(Root, "mtm_waitlist_test"));
    }

    [TestMethod]
    public void Service_DeploymentScopeTests_SqlRootFor_GivesACacheMirrorItsOwnTree()
    {
        var expected = Path.Combine(Root, "Mock");

        Assert.AreEqual(expected, DeploymentScope.SqlRootFor(Root, "mtm_mock"));
        Assert.AreEqual(expected, DeploymentScope.SqlRootFor(Root, "mtm_mock_test"));
        Assert.AreEqual(expected, DeploymentScope.SqlRootFor(Root, "MTM_MOCK_COPY"));
    }

    [TestMethod]
    public void Service_DeploymentScopeTests_SqlRootFor_RefusesAnotherApplicationsStore()
    {
        Assert.IsNull(DeploymentScope.SqlRootFor(Root, "mtm_receiving_application"));
        Assert.IsNull(DeploymentScope.SqlRootFor(Root, "mtm_wip_application_winforms"));
        Assert.IsNull(DeploymentScope.SqlRootFor(Root, "sakila"));
        Assert.IsNull(DeploymentScope.SqlRootFor(Root, "  "));
    }

    [TestMethod]
    public void Service_DeploymentScopeTests_UnsupportedDatabaseMessage_NamesTheDatabaseAndSaysNothingWillChange()
    {
        var message = DeploymentScope.UnsupportedDatabaseMessage("mtm_receiving_application");

        StringAssert.Contains(message, "mtm_receiving_application");
        StringAssert.Contains(message, "no scripts");
    }

    /// <summary>
    /// The picker offers this tool's four databases and nothing else, whatever else the server holds.
    /// </summary>
    /// <remarks>
    /// Measured on the plant server on 2026-11-30: the picker listed its own <c>_backup</c> copies and another
    /// application's stores — fourteen entries where four belong — because every name beginning <c>mtm_</c> was
    /// added. Each of those could be selected and then refused at Check, which reads as a broken tool rather than a
    /// list to choose from.
    /// </remarks>
    [TestMethod]
    public void Service_DeploymentScopeTests_OfferableOnly_KeepsThisToolsFourAndDropsCopiesAndOtherStores()
    {
        string[] serverHolds =
        [
            "information_schema",
            "easy_inventory",
            "mtm_waitlist",
            "mtm_waitlist_backup",
            "mtm_waitlist_test",
            "mtm_waitlist_test_backup",
            "mtm_mock",
            "mtm_mock_backup",
            "mtm_mock_test",
            "mtm_mock_test_backup",
            "mtm_receiving_application",
            "mtm_receiving_application_backup",
            "mtm_wip_application_winforms",
            "sakila"
        ];

        CollectionAssert.AreEqual(
            new[] { "mtm_waitlist", "mtm_waitlist_test", "mtm_mock", "mtm_mock_test" },
            DeploymentScope.OfferableOnly(Root, serverHolds).ToArray());
    }

    [TestMethod]
    public void Service_DeploymentScopeTests_IsOfferable_KeepsACopyAnOperatorMadeAndDropsTheSafetyCopy()
    {
        Assert.IsTrue(DeploymentScope.IsOfferable(Root, "mtm_waitlist_practice"));
        Assert.IsTrue(DeploymentScope.IsOfferable(Root, "MTM_MOCK_COPY"));
        Assert.IsFalse(DeploymentScope.IsOfferable(Root, "mtm_waitlist_backup"));
        Assert.IsFalse(DeploymentScope.IsOfferable(Root, "MTM_MOCK_TEST_BACKUP"));
        Assert.IsFalse(DeploymentScope.IsOfferable(Root, "mtm_receiving_application"));
    }
}
