using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Waitlist.Services;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.Services;

namespace MTM_Waitlist.Tests.Module_Setup.Services;

[TestClass]
public sealed class SetupPersistenceServiceTests
{
    [TestMethod]
    public async Task Service_SetupPersistenceServiceTests_SaveAsync_WhenBackendWritesNoRowsReturnsFailureAsync()
    {
        // "Writes no rows" is what the store reports when its procedure affects nothing. Driven by a stub so the
        // premise is deterministic and the test can never write to a live store (T155): the previous version
        // stood up the real helper server and relied on there being no store behind it.
        var activeJobCoordinator = new FakeActiveJobCoordinatorService(hasActiveJob: false);
        var mySqlHelperServer = new StubMySqlHelperServer(affectedRows: 0);
        var service = new SetupPersistenceService(activeJobCoordinator, mySqlHelperServer);

        var request = CreateRequest();
        var result = await service.SaveAsync(request, false);

        Assert.IsFalse(result.Success);
        Assert.IsFalse(result.RequiresReplacementConfirmation);
        Assert.IsTrue(result.Message.Contains("no rows", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual(0, activeJobCoordinator.RegisterCalls);
        // The failure came from the store's own save procedure, on the application store (FR-001).
        CollectionAssert.Contains(mySqlHelperServer.NonQueryProcedures, "sp_setup_save_setup");
    }

    [TestMethod]
    public async Task Service_SetupPersistenceServiceTests_SaveAsync_WhenActiveJobExistsWithoutForceReturnsReplacementPromptAsync()
    {
        var activeJobCoordinator = new FakeActiveJobCoordinatorService(hasActiveJob: true);
        var mySqlHelperServer = new StubMySqlHelperServer(affectedRows: 1);
        var service = new SetupPersistenceService(activeJobCoordinator, mySqlHelperServer);

        var request = CreateRequest();
        var result = await service.SaveAsync(request, false);

        Assert.IsFalse(result.Success);
        Assert.IsTrue(result.RequiresReplacementConfirmation);
        Assert.AreEqual(0, activeJobCoordinator.RegisterCalls);
        // The prompt is asked before anything is written, so no store is touched at all.
        Assert.AreEqual(0, mySqlHelperServer.NonQueryProcedures.Count);
    }

    [TestMethod]
    public async Task Service_SetupPersistenceServiceTests_SaveAsync_WritesTheDeclaredScrapForItsOwnSequenceAndThePickForTheRestAsync()
    {
        var activeJobCoordinator = new FakeActiveJobCoordinatorService(hasActiveJob: false);
        var mySqlHelperServer = new StubMySqlHelperServer(affectedRows: 1);
        var service = new SetupPersistenceService(activeJobCoordinator, mySqlHelperServer);
        var request = CreateRequest();
        request.SelectedScrapType = "Steel";
        request.SequenceNumbers = ["5", "10", "20", "900"];
        request.ScrapTypeOverridesBySequence = new Dictionary<string, string> { ["10"] = "Skeleton" };

        await service.SaveAsync(request, forceReplace: true);

        var scrapWrites = mySqlHelperServer.NonQueryCalls
            .Where(call => call.Procedure == "sp_setup_part_sequence_scrap_type_set")
            .Select(call => (ScrapType: Convert.ToString(call.Parameters["p_selected_scrap_type"]), Sequences: Convert.ToString(call.Parameters["p_sequence_numbers"])))
            .ToArray();
        Assert.AreEqual(2, scrapWrites.Length);
        Assert.AreEqual("Steel", scrapWrites[0].ScrapType);
        Assert.AreEqual("5,20,900", scrapWrites[0].Sequences);
        Assert.AreEqual("Skeleton", scrapWrites[1].ScrapType);
        Assert.AreEqual("10", scrapWrites[1].Sequences);
    }

    private static SetupSaveRequest CreateRequest()
    {
        return new SetupSaveRequest
        {
            WorkOrder = "WO-076951",
            PartNumber = "12345679",
            SequenceNumber = "20",
            WorkCenter = "Press 12"
        };
    }

    private sealed class FakeActiveJobCoordinatorService : IActiveJobCoordinatorService
    {
        private readonly bool _hasActiveJob;

        public FakeActiveJobCoordinatorService(bool hasActiveJob)
        {
            _hasActiveJob = hasActiveJob;
        }

        public int RegisterCalls { get; private set; }

        public Task<bool> HasActiveJobAsync(string workCenter, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_hasActiveJob);
        }

        public Task RegisterActiveJobAsync(SetupSaveRequest request, CancellationToken cancellationToken = default)
        {
            RegisterCalls++;
            return Task.CompletedTask;
        }
    }

    private sealed class StubMySqlHelperServer : IMySqlHelperServer
    {
        private static readonly IReadOnlyList<Dictionary<string, object?>> s_noRows =
            Array.Empty<Dictionary<string, object?>>();

        private readonly int _affectedRows;

        public StubMySqlHelperServer(int affectedRows)
        {
            _affectedRows = affectedRows;
        }

        public List<string> NonQueryProcedures { get; } = new();

        public List<(string Procedure, Dictionary<string, object?> Parameters)> NonQueryCalls { get; } = new();

        public Task<IReadOnlyList<Dictionary<string, object?>>> ExecuteStoredProcedureQueryAsync(
            string storedProcedureName,
            IReadOnlyDictionary<string, object?> parameters,
            MySqlDatabaseTarget databaseTarget,
            CancellationToken cancellationToken = default)
            => Task.FromResult(s_noRows);

        public Task<int> ExecuteStoredProcedureNonQueryAsync(
            string storedProcedureName,
            IReadOnlyDictionary<string, object?> parameters,
            MySqlDatabaseTarget databaseTarget,
            CancellationToken cancellationToken = default)
        {
            NonQueryProcedures.Add(storedProcedureName);
            NonQueryCalls.Add((storedProcedureName, parameters.ToDictionary(pair => pair.Key, pair => pair.Value)));
            return Task.FromResult(_affectedRows);
        }


    }
}
