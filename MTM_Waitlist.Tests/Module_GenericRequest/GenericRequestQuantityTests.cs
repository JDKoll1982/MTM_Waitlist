using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Data.Services;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The chosen sequence's operation state decides who owns the quantity, and the three answers stay distinguishable
/// (017-generic-wc-stated-part FR-009, FR-010, FR-011, FR-013, FR-014, FR-017).
/// </summary>
[TestClass]
public sealed class GenericRequestQuantityTests
{
    private const string StateScript = "GetPartSequenceState.sql";
    private const string WarehouseScript = "GetPartWarehouseQuantities.sql";

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_AnOpenOperationIsAnsweredByTheFloor()
    {
        var floor = new RecordingFloor((System.Collections.Generic.Dictionary<string, object?>[])[Row(("OperationQuantity", 12), ("LocationCount", 2))]);
        var partData = Create(State("R", isLastOperation: 0), floor);

        var reading = await partData.ReadQuantityAsync("100-AAA", "20");

        Assert.AreEqual(GenericRequestQuantityKind.OnHand, reading.Kind);
        Assert.AreEqual(12m, reading.Figure);
        Assert.AreEqual(SequenceSource.WipFloor, reading.AnsweredBy);
        Assert.AreEqual(GenericRequestPartStage.Wip, reading.Stage);
        Assert.AreEqual(1, floor.QueryCount, "an open sequence asks the floor exactly once");
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_AClosedOperationIsAnsweredByVisualByPartNumber()
    {
        var floor = new RecordingFloor([]);
        var partData = Create(State("C", isLastOperation: 1), floor);

        var reading = await partData.ReadQuantityAsync("100-AAA", "20");

        Assert.AreEqual(GenericRequestQuantityKind.OnHand, reading.Kind);
        Assert.AreEqual(30m, reading.Figure);
        Assert.AreEqual(SequenceSource.VisualOwnPart, reading.AnsweredBy);
        Assert.AreEqual(GenericRequestPartStage.FinishedGood, reading.Stage);
        Assert.AreEqual(0, floor.QueryCount, "a closed sequence never asks the floor");
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_AnOperationHandingThePartToOutsideServiceIsWorkInProgress()
    {
        var floor = new RecordingFloor((System.Collections.Generic.Dictionary<string, object?>[])[Row(("OperationQuantity", 12), ("LocationCount", 2))]);
        var partData = Create(State("R", isLastOperation: 0, nextResource: "Outside Service"), floor);

        var reading = await partData.ReadQuantityAsync("100-AAA", "90");

        Assert.AreEqual(GenericRequestQuantityKind.OnHand, reading.Kind);
        Assert.AreEqual(12m, reading.Figure, "an outside-service operation still has material on the floor");
        Assert.AreEqual(GenericRequestPartStage.OutsideService, reading.Stage, "outside service is its own process state");
        Assert.AreEqual(
            "Outside Service",
            reading.NextResource,
            "the reading carries where the operation hands the part on, which is the line a WIP tag prints");
        Assert.AreEqual(1, floor.QueryCount, "an open sequence asks the floor exactly once");
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_TheLastOpenOperationIsTheFinishedGoodEvenWhileStillOnTheFloor()
    {
        var floor = new RecordingFloor((System.Collections.Generic.Dictionary<string, object?>[])[Row(("OperationQuantity", 5), ("LocationCount", 1))]);
        var partData = Create(State("R", isLastOperation: 1, nextResource: string.Empty), floor);

        var reading = await partData.ReadQuantityAsync("100-AAA", "900");

        Assert.AreEqual(5m, reading.Figure);
        Assert.AreEqual(SequenceSource.WipFloor, reading.AnsweredBy, "the state still decides who owns the quantity");
        Assert.AreEqual(GenericRequestPartStage.FinishedGood, reading.Stage, "the last operation prints the FG tag");
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_A_LastOperationWithOutsideServiceNextResourceIsOutsideService()
    {
        var floor = new RecordingFloor((System.Collections.Generic.Dictionary<string, object?>[])[Row(("OperationQuantity", 5), ("LocationCount", 1))]);
        var executor = new FakeVisualQueryExecutor((script, _) =>
        {
            if (script.EndsWith("GetPartSequences.sql", StringComparison.OrdinalIgnoreCase))
            {
                return VisualQueryOutcome.Ok(
                    (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])
                    [
                        Row(
                            ("Sequence", "20"),
                            ("OperationStatus", "R"),
                            ("IsLastOperation", 1),
                            ("NextResourceId", "OUTSIDE_SERVICE"),
                            ("NextResource", "Outside Service"),
                            ("CancelledOnly", 0)),
                    ]);
            }

            if (script.EndsWith(StateScript, StringComparison.OrdinalIgnoreCase))
            {
                return VisualQueryOutcome.Ok(
                    (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])
                    [
                        Row(("OperationStatus", "R"), ("IsLastOperation", 1), ("NextResource", "")),
                    ]);
            }

            return VisualQueryOutcome.Ok(
                (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])
                [
                    Row(("WarehouseQuantity", 30m)),
                ]);
        });

        var partData = GenericRequestReadShapes.PartData(executor, new WipFloorInventoryService(floor));
        var reading = await partData.ReadQuantityAsync("100-AAA", "20");

        Assert.AreEqual(GenericRequestPartStage.OutsideService, reading.Stage);
        Assert.AreEqual("Outside Service", reading.NextResource);
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_ProcessStageComesFromThePartsAvailableSequences()
    {
        var cases = new (string Sequence, int IsLast, string NextResourceId, string NextResource, GenericRequestPartStage Expected)[]
        {
            ("19", 0, "252-GRP", "Final Inspection Group", GenericRequestPartStage.Wip),
            ("19", 0, "OUTSIDE_SERVICE", "Outside Service", GenericRequestPartStage.OutsideService),
            ("29", 1, string.Empty, string.Empty, GenericRequestPartStage.FinishedGood),
        };

        foreach (var testCase in cases)
        {
            var floor = new RecordingFloor([Row(("OperationQuantity", 12), ("LocationCount", 2))]);
            var executor = new FakeVisualQueryExecutor((script, _) =>
            {
                if (script.EndsWith("GetPartSequences.sql", StringComparison.OrdinalIgnoreCase))
                {
                    return VisualQueryOutcome.Ok(
                        (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])
                        [
                            Row(
                                ("Sequence", "19"),
                                ("OperationStatus", "R"),
                                ("IsLastOperation", testCase.Sequence == "19" ? testCase.IsLast : 0),
                                ("NextResourceId", testCase.Sequence == "19" ? testCase.NextResourceId : ""),
                                ("NextResource", testCase.Sequence == "19" ? testCase.NextResource : ""),
                                ("CancelledOnly", 0)),
                            Row(
                                ("Sequence", "29"),
                                ("OperationStatus", "R"),
                                ("IsLastOperation", testCase.Sequence == "29" ? testCase.IsLast : 1),
                                ("NextResourceId", ""),
                                ("NextResource", ""),
                                ("CancelledOnly", 0)),
                        ]);
                }

                if (script.EndsWith(StateScript, StringComparison.OrdinalIgnoreCase))
                {
                    return VisualQueryOutcome.Ok(
                        (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])
                        [
                            Row(("OperationStatus", "R"), ("IsLastOperation", 0), ("NextResource", "")),
                        ]);
                }

                return VisualQueryOutcome.Ok(
                    (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])
                    [
                        Row(("WarehouseQuantity", 30m)),
                    ]);
            });

            var partData = GenericRequestReadShapes.PartData(executor, new WipFloorInventoryService(floor));
            var reading = await partData.ReadQuantityAsync("53.2116.30.FB", testCase.Sequence);

            Assert.AreEqual(testCase.Expected, reading.Stage, $"sequence {testCase.Sequence} is misclassified");
        }
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_AnUnrecordedStateAsksTheFloorFirst()
    {
        var floor = new RecordingFloor((System.Collections.Generic.Dictionary<string, object?>[])[Row(("OperationQuantity", 7), ("LocationCount", 1))]);
        var partData = Create(State(status: null, isLastOperation: 0), floor);

        var reading = await partData.ReadQuantityAsync("100-AAA", "20");

        Assert.AreEqual(7m, reading.Figure);
        Assert.AreEqual(SequenceSource.WipFloor, reading.AnsweredBy);
        Assert.AreEqual(GenericRequestPartStage.Unknown, reading.Stage);
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_TheFloorHoldingNoneFallsBackToVisualByPartNumber()
    {
        var floor = new RecordingFloor((System.Collections.Generic.Dictionary<string, object?>[])[Row(("OperationQuantity", 0), ("LocationCount", 0))]);
        var partData = Create(State(status: null, isLastOperation: 0), floor);

        var reading = await partData.ReadQuantityAsync("100-AAA", "20");

        Assert.AreEqual(30m, reading.Figure);
        Assert.AreEqual(SequenceSource.VisualOwnPart, reading.AnsweredBy);
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_ZeroOnHandIsAFigureRatherThanAnAbsence()
    {
        var floor = new RecordingFloor((System.Collections.Generic.Dictionary<string, object?>[])[Row(("OperationQuantity", 0), ("LocationCount", 0))]);
        var partData = Create(State("U", isLastOperation: 0), floor, visualFigure: 0m);

        var reading = await partData.ReadQuantityAsync("100-AAA", "20");

        Assert.AreEqual(GenericRequestQuantityKind.OnHand, reading.Kind);
        Assert.AreEqual(0m, reading.Figure);
        Assert.IsTrue(reading.IsAnswered);
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_AnUnreadableStateIsUnavailableAndReportsNoFigure()
    {
        var floor = new RecordingFloor((System.Collections.Generic.Dictionary<string, object?>[])[Row(("OperationQuantity", 12), ("LocationCount", 2))]);
        var executor = new FakeVisualQueryExecutor(
            (script, _) => script.EndsWith(StateScript, StringComparison.OrdinalIgnoreCase)
                ? VisualQueryOutcome.Unreachable("the plant system is down")
                : VisualQueryOutcome.Ok((System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[Row(("WarehouseQuantity", 30))]));

        var partData = GenericRequestReadShapes.PartData(executor, new WipFloorInventoryService(floor));

        var reading = await partData.ReadQuantityAsync("100-AAA", "20");

        Assert.AreEqual(GenericRequestPresentation.Unavailable, reading.Presentation);
        Assert.IsNull(reading.Figure);
        Assert.IsFalse(reading.IsAnswered);
    }

    private static Func<string, IReadOnlyDictionary<string, object?>, VisualQueryOutcome> State(
        string? status,
        int isLastOperation,
        string nextResource = "") =>
        (script, _) => script.EndsWith(StateScript, StringComparison.OrdinalIgnoreCase)
            ? VisualQueryOutcome.Ok(
            (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[
                Row(("OperationStatus", status), ("IsLastOperation", isLastOperation), ("NextResource", nextResource)),
            ])
            : VisualQueryOutcome.Ok([]);

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_ACoilsPartWideFigureAddsUpTheFloorsLocations()
    {
        var floor = new RecordingFloor((System.Collections.Generic.Dictionary<string, object?>[])[
            Row(("Location", "A-01"), ("Quantity", 7m)),
            Row(("Location", "B-02"), ("Quantity", 5.5m))]);
        var partData = Create(State("R", isLastOperation: 0), floor);

        var reading = await partData.ReadPartQuantityAsync("MMC0000658");

        Assert.AreEqual(GenericRequestQuantityKind.OnHand, reading.Kind);
        Assert.AreEqual(12.5m, reading.Figure, "the part-wide figure is every location's stock added up");
        Assert.AreEqual(SequenceSource.WipFloor, reading.AnsweredBy);
        Assert.AreEqual(1, floor.QueryCount, "one floor read answers the whole part");
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_APartTheFloorDoesNotHoldIsAnsweredByVisualPartWide()
    {
        var floor = new RecordingFloor([]);
        var partData = Create(State("R", isLastOperation: 0), floor, visualFigure: 42m);

        var reading = await partData.ReadPartQuantityAsync("MMF0005511");

        Assert.AreEqual(GenericRequestQuantityKind.OnHand, reading.Kind);
        Assert.AreEqual(42m, reading.Figure, "nothing on the floor leaves Visual answering for the whole part");
        Assert.AreEqual(SequenceSource.VisualOwnPart, reading.AnsweredBy);
    }

    [TestMethod]
    public async Task Audit_GenericRequestQuantityTests_AnUnansweredPartWideFigureIsUnavailableRatherThanZero()
    {
        var executor = new FakeVisualQueryExecutor((_, _) => VisualQueryOutcome.Unreachable("the plant system is down"));
        var partData = GenericRequestReadShapes.PartData(
            executor,
            new WipFloorInventoryService(new RecordingFloor([])));

        var reading = await partData.ReadPartQuantityAsync("MMC0000658");

        Assert.AreEqual(GenericRequestPresentation.Unavailable, reading.Presentation);
        Assert.IsNull(reading.Figure, "a read that failed is not a confident zero");
    }

    private static GenericRequestPartData Create(
        Func<string, IReadOnlyDictionary<string, object?>, VisualQueryOutcome> visual,
        RecordingFloor floor,
        decimal visualFigure = 30m)
    {
        var executor = new FakeVisualQueryExecutor(
            (script, parameters) => script.EndsWith(StateScript, StringComparison.OrdinalIgnoreCase)
                ? visual(script, parameters)
                : VisualQueryOutcome.Ok((System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[Row(("WarehouseQuantity", visualFigure))]));

        return GenericRequestReadShapes.PartData(executor, new WipFloorInventoryService(floor));
    }

    private static Dictionary<string, object?> Row(params (string Key, object? Value)[] values)
    {
        var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in values)
        {
            row[key] = value;
        }

        return row;
    }

    /// <summary>The floor's store, answering the same rows to every script and counting how often it was asked.</summary>
    private sealed class RecordingFloor : IMySqlHelperServer, IReviewedQueueScriptReader
    {
        private readonly IReadOnlyList<Dictionary<string, object?>> _rows;

        public RecordingFloor(IReadOnlyList<Dictionary<string, object?>> rows) => _rows = rows;

        public int QueryCount { get; private set; }

        public Task<IReadOnlyList<Dictionary<string, object?>>> ExecuteStoredProcedureQueryAsync(
            string storedProcedureName,
            IReadOnlyDictionary<string, object?> parameters,
            MySqlDatabaseTarget databaseTarget,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Dictionary<string, object?>>>(Array.Empty<Dictionary<string, object?>>());

        public Task<int> ExecuteStoredProcedureNonQueryAsync(
            string storedProcedureName,
            IReadOnlyDictionary<string, object?> parameters,
            MySqlDatabaseTarget databaseTarget,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<IReadOnlyList<Dictionary<string, object?>>?> ExecuteReviewedScriptQueryAsync(
            string reviewedScriptName,
            IReadOnlyDictionary<string, object?> parameters,
            CancellationToken cancellationToken = default)
        {
            QueryCount++;
            return Task.FromResult<IReadOnlyList<Dictionary<string, object?>>?>(_rows);
        }
    }
}
