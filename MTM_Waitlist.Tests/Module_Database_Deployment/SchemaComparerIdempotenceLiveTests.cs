using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Database_Deployment.Services;

namespace MTM_Waitlist.Tests.Module_Database_Deployment;

/// <summary>
/// A store that a deployment has just brought up to date must check clean on the next run.
/// </summary>
/// <remarks>
/// The plan used to offer the same work again and again: every procedure and view was listed whether or not the
/// store already ran it, every documented column read as "comment differs" because the expected schema was built
/// without the description file, and the working table a migration seed keeps for its own rollback was offered as a
/// leftover to drop. An operator who saw "updated" followed by "needs updating" had no way to tell the two apart, and
/// a save that always reports work makes a real difference impossible to spot.
/// </remarks>
[TestClass]
public sealed class SchemaComparerIdempotenceLiveTests
{
    [TestMethod]
    public async Task Service_SchemaComparerIdempotenceLiveTests_BuildPlanAsync_FindsNothingInAStoreItHasJustDeployed()
    {
        var gateway = new Service_MySqlGateway(DeploymentTestServer.Resolve());
        var catalog = new Service_ObjectCatalog(new Service_DeploymentSettings().SqlRoot);
        var engine = new Service_DeploymentEngine(gateway, catalog, new DatabaseBackup(gateway));
        var comparer = new Service_SchemaComparer(gateway, catalog);

        try
        {
            await DeploymentTestServer.DropAsync(gateway).ConfigureAwait(false);

            var deployed = await engine
                .RebuildAsync(DeploymentTestServer.ScratchDatabase, null, CancellationToken.None)
                .ConfigureAwait(false);

            Assert.IsTrue(deployed.IsSuccess, deployed.ToReportText());

            var plan = await comparer
                .BuildPlanAsync(DeploymentTestServer.ScratchDatabase, null, CancellationToken.None)
                .ConfigureAwait(false);

            Assert.AreEqual(
                0,
                plan.Changes.Count,
                "the store was just deployed from these scripts, so the next check has nothing to offer: "
                + string.Join(" | ", plan.Changes.Select(change => change.DisplayText)));
        }
        finally
        {
            await DeploymentTestServer.DropAsync(gateway).ConfigureAwait(false);
        }
    }

    [TestMethod]
    public async Task Service_SchemaComparerIdempotenceLiveTests_BuildPlanAsync_OffersAProcedureThatWasChangedInTheStore()
    {
        var gateway = new Service_MySqlGateway(DeploymentTestServer.Resolve());
        var catalog = new Service_ObjectCatalog(new Service_DeploymentSettings().SqlRoot);
        var engine = new Service_DeploymentEngine(gateway, catalog, new DatabaseBackup(gateway));
        var comparer = new Service_SchemaComparer(gateway, catalog);

        try
        {
            await DeploymentTestServer.DropAsync(gateway).ConfigureAwait(false);

            var deployed = await engine
                .RebuildAsync(DeploymentTestServer.ScratchDatabase, null, CancellationToken.None)
                .ConfigureAwait(false);

            Assert.IsTrue(deployed.IsSuccess, deployed.ToReportText());

            // Someone edited the stored procedure by hand. A check that only compared names would miss this, which is
            // why the comparison reads the text MySQL stored.
            await DeploymentTestServer
                .ExecuteAsync(
                    gateway,
                    DeploymentTestServer.ScratchDatabase,
                    "DROP PROCEDURE IF EXISTS sp_auth_roles_list;"
                    + "CREATE PROCEDURE sp_auth_roles_list() SELECT 1 AS role_id;")
                .ConfigureAwait(false);

            var plan = await comparer
                .BuildPlanAsync(DeploymentTestServer.ScratchDatabase, null, CancellationToken.None)
                .ConfigureAwait(false);

            var offered = plan.Changes
                .Where(change => change.Kind == MTM_Database_Deployment.Models.Enum_ChangeKind.UpdateProcedure)
                .Select(change => change.Target)
                .ToList();

            Assert.AreEqual(1, offered.Count, "the edited procedure was not offered for deployment again");
            StringAssert.Contains(offered[0], "sp_auth_roles_list");
        }
        finally
        {
            await DeploymentTestServer.DropAsync(gateway).ConfigureAwait(false);
        }
    }
}
