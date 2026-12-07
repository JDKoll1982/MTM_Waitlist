using Microsoft.Extensions.Options;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Core.Services;

namespace MTM_Waitlist.Tests.Core.Services;

/// <summary>
/// Opt-in live check that the reviewed WIP floor queue scripts still execute against a real
/// <c>mtm_wip_application_winforms</c> store.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists.</b> The floor scripts are checked-in statement text, not stored procedures, so nothing
/// compiles them. A change that reads correctly and fails at the server — a grouped query whose ORDER BY binds to
/// an ungrouped column, for instance, which MySQL rejects under <c>ONLY_FULL_GROUP_BY</c> with ERROR 1055 — reaches
/// the screen as "the WIP application could not be reached", because the seam reports any execution fault as an
/// unavailable store. That happened on 2026-12-07 and cost a debugging round trip through the app to find.
/// </para>
/// <para>
/// <b>How it runs.</b> Point <c>MTM_WAITLIST_TEST_DB_CONNECTION_STRING</c> at a MySQL instance that holds the
/// floor schema; the WIP target reuses that host with the database name overridden, exactly as the application
/// does. A term no floor part carries keeps the reads read-only and empty. Without the variable every test reports
/// inconclusive, so the suite stays green off the plant network.
/// </para>
/// </remarks>
[TestClass]
public sealed class WipFloorQueueScriptLiveTests
{
    private const string ConnectionStringVariable = "MTM_WAITLIST_TEST_DB_CONNECTION_STRING";

    /// <summary>
    /// Every floor read the generic request makes executes its SQL and answers, rather than being reported as an
    /// unreachable store.
    /// </summary>
    [TestMethod]
    public async Task Service_WipFloorQueueScriptLiveTests_TheGenericRequestsFloorReads_ExecuteAgainstTheStore()
    {
        var floor = CreateFloorService();

        // A term nothing on the floor carries: the scripts still run their full statement, and answer nothing.
        var term = $"ZZ-{Guid.NewGuid():N}";

        var matches = await floor.FindPartMatchesAsync(term);
        var operations = await floor.GetPartOperationsAsync(term);
        var quantity = await floor.GetOperationQuantityAsync(term, "10");

        Assert.IsTrue(
            matches.Succeeded,
            "GetWipInventoryPartMatches must execute; a SQL fault is reported to the screen as an unreachable store.");
        Assert.IsTrue(
            operations.Succeeded,
            "GetWipPartOperations must execute; a SQL fault is reported to the screen as an unreachable store.");
        Assert.IsTrue(
            quantity.Succeeded,
            "GetWipOperationQuantity must execute; a SQL fault is reported to the screen as an unreachable store.");
        Assert.AreEqual(0, matches.Rows.Count, "a term no part carries answers no card");
    }

    private static WipFloorInventoryService CreateFloorService()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Assert.Inconclusive($"{ConnectionStringVariable} is not set; skipping the live floor-script check.");
        }

        var helper = new MySqlHelperServer(
            Options.Create(new WaitlistDatabaseOptions { ConnectionString = connectionString! }));

        return new WipFloorInventoryService(helper);
    }
}
