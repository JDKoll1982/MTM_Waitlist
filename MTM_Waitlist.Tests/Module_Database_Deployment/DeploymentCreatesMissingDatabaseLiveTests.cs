using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Database_Deployment.Services;

namespace MTM_Waitlist.Tests.Module_Database_Deployment;

/// <summary>
/// A database that does not exist yet is the ordinary case for a first install, a practice copy and a scratch store:
/// the operator has an empty schema name and presses Save.
/// </summary>
/// <remarks>
/// The copy step already reports "does not exist yet, so there was nothing to copy" and continues, so the run used to
/// carry on into the table scripts against a schema that was not there. The first <c>CREATE TABLE</c> failed with
/// "Unknown database", the operator saw only "Something went wrong", and the store was left untouched with no hint
/// that the name did not exist. The run creates the database instead.
/// </remarks>
[TestClass]
public sealed class DeploymentCreatesMissingDatabaseLiveTests
{
    [TestMethod]
    public async Task Service_DeploymentEngineLiveTests_ApplyAsync_CreatesADatabaseThatDoesNotExistYet()
    {
        var gateway = new Service_MySqlGateway(DeploymentTestServer.Resolve());
        var catalog = new Service_ObjectCatalog(new Service_DeploymentSettings().SqlRoot);
        var engine = new Service_DeploymentEngine(gateway, catalog, new DatabaseBackup(gateway));
        var comparer = new Service_SchemaComparer(gateway, catalog);
        var database = DeploymentTestServer.ScratchDatabase;

        try
        {
            await DeploymentTestServer.DropAsync(gateway).ConfigureAwait(false);

            // Building the plan against an absent database is what the wizard does: the store reads as empty, so
            // every shipped table is offered.
            var plan = await comparer.BuildPlanAsync(database, null, CancellationToken.None).ConfigureAwait(false);
            Assert.IsTrue(plan.Changes.Count > 0, "an absent database should have everything to deploy");

            var result = await engine.ApplyAsync(plan, false, null, CancellationToken.None).ConfigureAwait(false);

            Assert.IsTrue(result.IsSuccess, result.ToReportText());
            Assert.IsTrue(
                await DeploymentTestServer.CountTablesAsync(gateway, database, "core_users_profiles").ConfigureAwait(false) > 0,
                "the run reported success but the database it was pointed at still holds no tables");
        }
        finally
        {
            await DeploymentTestServer.DropAsync(gateway).ConfigureAwait(false);
        }
    }
}
