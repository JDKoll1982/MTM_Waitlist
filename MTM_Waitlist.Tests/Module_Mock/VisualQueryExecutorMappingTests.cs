using System.Data;

using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Mock.Services;

namespace MTM_Waitlist.Tests.Module_Mock;

/// <summary>
/// The parts of a Visual read that do not need a SQL Server: how a parameter is named, how a returned row is
/// shaped, and which failures are configuration faults rather than unreachability.
/// </summary>
/// <remarks>
/// The distinction matters because only unreachability may be replaced by the mirror. A missing script or a
/// missing connection is a configuration fault, so these cases assert that each one reports
/// <see cref="VisualQueryStatus.Failed"/> and never <see cref="VisualQueryStatus.Unreachable"/>.
/// </remarks>
[TestClass]
public sealed class VisualQueryExecutorMappingTests
{
    [TestMethod]
    public void Service_VisualQueryExecutorMappingTests_AddParameters_PrefixesTheAtSignTheScriptExpects()
    {
        using var command = new SqlCommand();
        var parameters = new Dictionary<string, object?> { ["workOrder"] = "WO-1", ["part"] = "P-2" };

        VisualQueryExecutor.AddParameters(command, parameters);

        CollectionAssert.AreEquivalent(
            new[] { "@workOrder", "@part" },
            command.Parameters.Cast<SqlParameter>().Select(parameter => parameter.ParameterName).ToArray(),
            "A script reads its inputs by the at-signed name, so the executor supplies that name for it.");
    }

    [TestMethod]
    public void Service_VisualQueryExecutorMappingTests_AddParameters_KeepsANameThatAlreadyCarriesTheAtSign()
    {
        using var command = new SqlCommand();
        var parameters = new Dictionary<string, object?> { ["@workOrder"] = "WO-1" };

        VisualQueryExecutor.AddParameters(command, parameters);

        Assert.AreEqual("@workOrder", command.Parameters[0].ParameterName, "A doubled at sign would never bind.");
    }

    [TestMethod]
    public void Service_VisualQueryExecutorMappingTests_AddParameters_SendsANullAsADatabaseNull()
    {
        using var command = new SqlCommand();
        var parameters = new Dictionary<string, object?> { ["note"] = null };

        VisualQueryExecutor.AddParameters(command, parameters);

        Assert.AreEqual(DBNull.Value, command.Parameters[0].Value, "A null parameter must reach the server as DBNull.");
    }

    [TestMethod]
    public async Task Service_VisualQueryExecutorMappingTests_ReadRowsAsync_ReturnsEveryRowInTheOrderTheReaderYieldsThem()
    {
        using var reader = Reader(
            ["Part", "Quantity"],
            ["P-1", 4],
            ["P-2", 9]);

        var rows = await VisualQueryExecutor.ReadRowsAsync(reader, CancellationToken.None);

        Assert.AreEqual(2, rows.Count);
        Assert.AreEqual("P-1", rows[0]["Part"]);
        Assert.AreEqual("P-2", rows[1]["Part"]);
        Assert.AreEqual(9, rows[1]["Quantity"]);
    }

    [TestMethod]
    public async Task Service_VisualQueryExecutorMappingTests_ReadRowsAsync_WithNoRowsReturnsAnEmptyListRatherThanNull()
    {
        using var reader = Reader(["Part", "Quantity"]);

        var rows = await VisualQueryExecutor.ReadRowsAsync(reader, CancellationToken.None);

        Assert.IsNotNull(rows);
        Assert.AreEqual(0, rows.Count, "A reachable source answering with no rows is a real answer.");
    }

    [TestMethod]
    public void Service_VisualQueryExecutorMappingTests_ReadRow_ReportsADatabaseNullAsNull()
    {
        using var reader = Reader(["Part", "Note"], ["P-1", null]);
        Assert.IsTrue(reader.Read());

        var row = VisualQueryExecutor.ReadRow(reader);

        Assert.AreEqual("P-1", row["Part"]);
        Assert.IsNull(row["Note"], "A database null becomes a null, not DBNull, so a caller can test it plainly.");
    }

    [TestMethod]
    public void Service_VisualQueryExecutorMappingTests_ReadRow_KeysAColumnNameWhateverItsCasingIs()
    {
        using var reader = Reader(["PartNumber"], ["P-1"]);
        Assert.IsTrue(reader.Read());

        var row = VisualQueryExecutor.ReadRow(reader);

        Assert.AreEqual("P-1", row["partnumber"], "A script and its caller may disagree on casing.");
    }

    [TestMethod]
    public async Task Service_VisualQueryExecutorMappingTests_ExecuteAsync_WithAMissingScriptReportsAConfigurationFaultNotUnreachability()
    {
        var executor = new VisualQueryExecutor(new StubScriptStore(string.Empty), new StubConnectionProvider("Server=X"));

        var outcome = await executor.ExecuteAsync("Database/missing.sql", new Dictionary<string, object?>());

        Assert.AreEqual(
            VisualQueryStatus.Failed,
            outcome.Status,
            "A script that is not in the content root says nothing about whether Infor Visual answers, so it may not route to the mirror.");
        StringAssert.Contains(outcome.Reason, "not found");
    }

    [TestMethod]
    public async Task Service_VisualQueryExecutorMappingTests_ExecuteAsync_WithoutAConfiguredConnectionReportsAConfigurationFault()
    {
        var executor = new VisualQueryExecutor(new StubScriptStore("SELECT 1"), new StubConnectionProvider(string.Empty));

        var outcome = await executor.ExecuteAsync("Database/script.sql", new Dictionary<string, object?>());

        Assert.AreEqual(VisualQueryStatus.Failed, outcome.Status, "No configured source is a setup fault, not a source that is down.");
        StringAssert.Contains(outcome.Reason, "No Infor Visual connection is configured");
    }

    [TestMethod]
    public async Task Service_VisualQueryExecutorMappingTests_ExecuteAsync_RefusesABlankScriptPath()
    {
        var executor = new VisualQueryExecutor(new StubScriptStore("SELECT 1"), new StubConnectionProvider("Server=X"));

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => executor.ExecuteAsync("  ", new Dictionary<string, object?>()));
    }

    [TestMethod]
    public async Task Service_VisualQueryExecutorMappingTests_ExecuteAsync_RefusesMissingParameters()
    {
        var executor = new VisualQueryExecutor(new StubScriptStore("SELECT 1"), new StubConnectionProvider("Server=X"));

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => executor.ExecuteAsync("Database/script.sql", null!));
    }

    [TestMethod]
    public void Service_VisualQueryExecutorMappingTests_TheExecutorRefusesToBeBuiltWithoutItsDependencies()
    {
        Assert.ThrowsExactly<ArgumentNullException>(
            () => new VisualQueryExecutor(null!, new StubConnectionProvider("Server=X")));
        Assert.ThrowsExactly<ArgumentNullException>(
            () => new VisualQueryExecutor(new StubScriptStore("SELECT 1"), null!));
    }

    private static DataTableReader Reader(string[] columns, params object?[][] rows)
    {
        var table = new DataTable();
        foreach (var column in columns)
        {
            _ = table.Columns.Add(column, typeof(object));
        }

        foreach (var values in rows)
        {
            _ = table.Rows.Add(values);
        }

        return table.CreateDataReader();
    }

    private sealed class StubScriptStore(string script) : IInforVisualScriptStore
    {
        public Task<string> LoadAsync(string relativePath, CancellationToken cancellationToken = default) =>
            Task.FromResult(script);
    }

    private sealed class StubConnectionProvider(string connectionString) : IVisualConnectionStringProvider
    {
        public string Resolve() => connectionString;
    }
}
