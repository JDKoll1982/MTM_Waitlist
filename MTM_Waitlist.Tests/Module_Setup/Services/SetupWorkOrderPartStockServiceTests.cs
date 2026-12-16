using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.Services;
using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Setup.Services;

/// <summary>
/// The work order's own-part subordinate row (the WIP row) takes its operation and its stock from the database that
/// owns the part at the operation being set up — the WIP floor for a work in process or outside service (Yellow)
/// sequence, Infor Visual for a finished goods (Green) one, never both.
/// </summary>
[TestClass]
public sealed class SetupWorkOrderPartStockServiceTests
{
    private const string WorkOrder = "WO-076573";
    private const string PartNumber = "7445879";

    [TestMethod]
    public async Task Service_SetupWorkOrderPartStockServiceTests_YellowRow_ReadsTheWipFloorsLocationsAndNamesTheOperation()
    {
        // WO-076573: 5 (die shop), 10, 20, 900 = OUTSIDE_SERVICE last. Setting up sequence 20 -> outside service
        // (Yellow), the part comes from operation 10.
        var partSequences = new FakeVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow>(OutsideServiceWorkOrderRows());
        var wip = new StubReviewedScriptReader(
        [
            WipLocation("R-A1-30", 5m),
            WipLocation("R-L1-04", 7m),
        ]);
        var service = new SetupWorkOrderPartStockService(partSequences, new WipFloorInventoryService(wip));
        var rows = new[] { WipRow(location: "FG", onHand: 38m) };

        await service.ApplyWorkOrderPartStockAsync(WorkOrder, PartNumber, "20", rows);

        Assert.AreEqual("10", rows[0].Operation, "the operation is the previous production operation the part comes from");
        Assert.AreEqual(2, rows[0].LocationCount);
        Assert.AreEqual("Multiple", rows[0].LocationDisplay);
        Assert.IsTrue(rows[0].ShowsLocationLink);
        Assert.IsFalse(rows[0].ShowsLocationText);
        Assert.AreEqual(12m, rows[0].OnHandQuantity, "the on hand is the WIP floor's stock, not Infor Visual's 38");
        Assert.AreEqual("GetWipInventoryLocations", wip.LastScriptName);
    }

    [TestMethod]
    public async Task Service_SetupWorkOrderPartStockServiceTests_YellowRow_OneWipLocationNamesItAndIsNotALink()
    {
        var partSequences = new FakeVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow>(OutsideServiceWorkOrderRows());
        var wip = new StubReviewedScriptReader([WipLocation("R-L1-04", 12m)]);
        var service = new SetupWorkOrderPartStockService(partSequences, new WipFloorInventoryService(wip));
        var rows = new[] { WipRow(location: "FG", onHand: 38m) };

        await service.ApplyWorkOrderPartStockAsync(WorkOrder, PartNumber, "20", rows);

        Assert.AreEqual(1, rows[0].LocationCount);
        Assert.AreEqual("R-L1-04", rows[0].LocationDisplay);
        Assert.IsFalse(rows[0].ShowsLocationLink);
        Assert.IsTrue(rows[0].ShowsLocationText);
        Assert.AreEqual(12m, rows[0].OnHandQuantity);
    }

    [TestMethod]
    public async Task Service_SetupWorkOrderPartStockServiceTests_YellowRow_NoWipStockReadsUnassignedAndZero()
    {
        var partSequences = new FakeVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow>(OutsideServiceWorkOrderRows());
        var wip = new StubReviewedScriptReader([]);
        var service = new SetupWorkOrderPartStockService(partSequences, new WipFloorInventoryService(wip));
        var rows = new[] { WipRow(location: "FG", onHand: 38m) };

        await service.ApplyWorkOrderPartStockAsync(WorkOrder, PartNumber, "20", rows);

        Assert.AreEqual(0, rows[0].LocationCount);
        Assert.AreEqual("Unassigned", rows[0].LocationDisplay);
        Assert.AreEqual(0m, rows[0].OnHandQuantity, "no WIP stock is a real zero, never Infor Visual's finished-goods figure");
        Assert.IsFalse(rows[0].ShowsLocationLink);
        Assert.AreEqual("10", rows[0].Operation);
    }

    [TestMethod]
    public async Task Service_SetupWorkOrderPartStockServiceTests_LastOperationOutsideService_IsYellowToo()
    {
        // Setting up sequence 900 — the OUTSIDE_SERVICE operation itself, the last one. The work order's last run is
        // outside service, so the part is Yellow there as well: the previous operation is 20 and the stock is the
        // WIP floor's.
        var partSequences = new FakeVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow>(OutsideServiceWorkOrderRows());
        var wip = new StubReviewedScriptReader([WipLocation("R-A1-30", 4m)]);
        var service = new SetupWorkOrderPartStockService(partSequences, new WipFloorInventoryService(wip));
        var rows = new[] { WipRow(location: "FG", onHand: 38m) };

        await service.ApplyWorkOrderPartStockAsync(WorkOrder, PartNumber, "900", rows);

        Assert.AreEqual("20", rows[0].Operation);
        Assert.AreEqual("R-A1-30", rows[0].LocationDisplay);
        Assert.AreEqual(4m, rows[0].OnHandQuantity);
    }

    [TestMethod]
    public async Task Service_SetupWorkOrderPartStockServiceTests_GreenRow_KeepsTheVisualValuesAndNamesNoOperation()
    {
        // A work order that ends in house: sequence 20 is its last operation and nothing follows it -> finished goods
        // (Green) -> Infor Visual's own location and quantity stay on the row, and a finished part has no operation.
        var partSequences = new FakeVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow>([
            Row("5", isLast: false, nextResourceId: "500-GRP"),
            Row("10", isLast: false, nextResourceId: "100-07"),
            Row("20", isLast: true, nextResourceId: string.Empty),
        ]);
        var wip = new StubReviewedScriptReader([WipLocation("R-A1-30", 4m)]);
        var service = new SetupWorkOrderPartStockService(partSequences, new WipFloorInventoryService(wip));
        var rows = new[] { WipRow(location: "FG", onHand: 38m) };

        await service.ApplyWorkOrderPartStockAsync(WorkOrder, PartNumber, "20", rows);

        Assert.AreEqual(string.Empty, rows[0].Operation, "a finished-goods row names no operation");
        Assert.IsFalse(rows[0].ShowsOperation);
        Assert.AreEqual("FG", rows[0].LocationDisplay, "a finished-goods row keeps Infor Visual's location");
        Assert.AreEqual(38m, rows[0].OnHandQuantity);
        Assert.AreEqual(0, wip.QueryCallCount, "the WIP floor is not asked for a finished-goods part");
    }

    [TestMethod]
    public async Task Service_SetupWorkOrderPartStockServiceTests_NoWipRow_ReadsNothing()
    {
        var partSequences = new FakeVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow>(OutsideServiceWorkOrderRows());
        var wip = new StubReviewedScriptReader([WipLocation("R-A1-30", 4m)]);
        var service = new SetupWorkOrderPartStockService(partSequences, new WipFloorInventoryService(wip));
        var rows = new[]
        {
            new SetupSubordinatePart
            {
                Category = "Coil",
                PartNumber = "MMC0001000",
                Location = "Rack A1",
                OnHandQuantity = 15000m,
            },
        };

        await service.ApplyWorkOrderPartStockAsync(WorkOrder, PartNumber, "20", rows);

        Assert.AreEqual(0, partSequences.ReadCount, "no WIP row means no routing read");
        Assert.AreEqual(0, wip.QueryCallCount, "no WIP row means no WIP floor read");
        Assert.AreEqual("Rack A1", rows[0].LocationDisplay);
        Assert.AreEqual(15000m, rows[0].OnHandQuantity);
    }

    private static SetupSubordinatePart WipRow(string location, decimal onHand) => new()
    {
        Category = "WIP",
        PartNumber = PartNumber,
        Description = "Bracket Tube",
        Location = location,
        OnHandQuantity = onHand,
    };

    /// <summary>
    /// WO-076573's routing for part 7445879 as the classification read now answers it: 5 die shop, 10 laser, 20
    /// brake press, 900 OUTSIDE_SERVICE and last — the last operation names its own OUTSIDE_SERVICE resource as its
    /// next resource, so it is outside service rather than finished goods.
    /// </summary>
    private static IReadOnlyList<VisualPartSequencesRow> OutsideServiceWorkOrderRows() =>
    [
        Row("5", isLast: false, nextResourceId: "060-03"),
        Row("10", isLast: false, nextResourceId: "100-07"),
        Row("20", isLast: false, nextResourceId: "OUTSIDE_SERVICE"),
        Row("900", isLast: true, nextResourceId: "OUTSIDE_SERVICE"),
    ];

    private static VisualPartSequencesRow Row(string sequence, bool isLast, string nextResourceId) => new()
    {
        Sequence = sequence,
        Description = "Shop resource",
        OperationStatus = "R",
        IsLastOperation = isLast ? 1 : 0,
        NextResourceId = nextResourceId,
        SequenceSource = "OwnPart",
        WorkOrderType = "W",
        WorkOrderBaseId = WorkOrder,
        WorkOrderLotId = "1",
        WorkOrderSplitId = "0",
        WorkOrderSubId = "0",
    };

    private static Dictionary<string, object?> WipLocation(string location, decimal quantity) => new()
    {
        ["Location"] = location,
        ["Quantity"] = quantity,
    };

    private sealed class StubReviewedScriptReader : IReviewedQueueScriptReader
    {
        private readonly IReadOnlyList<Dictionary<string, object?>> _rows;

        public StubReviewedScriptReader(IReadOnlyList<Dictionary<string, object?>> rows) => _rows = rows;

        public int QueryCallCount { get; private set; }

        public string? LastScriptName { get; private set; }

        public Task<IReadOnlyList<Dictionary<string, object?>>?> ExecuteReviewedScriptQueryAsync(
            string reviewedScriptName,
            IReadOnlyDictionary<string, object?> parameters,
            CancellationToken cancellationToken = default)
        {
            QueryCallCount++;
            LastScriptName = reviewedScriptName;
            return Task.FromResult<IReadOnlyList<Dictionary<string, object?>>?>(_rows);
        }
    }
}
