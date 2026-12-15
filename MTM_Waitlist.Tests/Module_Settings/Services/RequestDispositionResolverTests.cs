using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Settings.Services;

[TestClass]
public sealed class RequestDispositionResolverTests
{
    [TestMethod]
    public async Task Service_RequestDispositionResolverTests_GetClassificationAsync_UsesTheSequenceRuleAndIgnoresNonConformingStock()
    {
        var resolver = Create(
            SequenceRow("19", isLast: false, nextResourceId: "252-GRP"),
            SequenceRow("29", isLast: true, nextResourceId: string.Empty, operationStatus: "R"));

        var classification = await resolver.GetClassificationAsync(
            "WO-074784",
            "53.2116.30.FB",
            "100-03",
            sequence: "19");

        Assert.AreEqual(RequestDisposition.WorkInProcess, classification.Disposition);
        Assert.AreEqual(RequestDisposition.WorkInProcess, classification.ProductDisposition);
        Assert.IsFalse(classification.IsOutsideServiceWork);
        Assert.IsTrue(classification.HasNonconformingStock, "NCM stock stays visible as its own signal");
    }

    [TestMethod]
    public async Task Service_RequestDispositionResolverTests_GetClassificationAsync_LastAvailableSequenceIsFinishedGoods()
    {
        var resolver = Create(
            SequenceRow("19", isLast: false, nextResourceId: "252-GRP"),
            SequenceRow("29", isLast: true, nextResourceId: string.Empty, operationStatus: "U"));

        var classification = await resolver.GetClassificationAsync(
            "WO-074784",
            "53.2116.30.FB",
            "100-03",
            sequence: "29");

        Assert.AreEqual(RequestDisposition.FinishedGoods, classification.Disposition);
        Assert.AreEqual(RequestDisposition.FinishedGoods, classification.ProductDisposition);
        Assert.IsFalse(classification.IsOutsideServiceWork);
    }

    [TestMethod]
    public async Task Service_RequestDispositionResolverTests_GetClassificationAsync_NextResourceOutsideServiceIsOutsideService()
    {
        var resolver = Create(
            SequenceRow("19", isLast: false, nextResourceId: "OUTSIDE_SERVICE"),
            SequenceRow("29", isLast: true, nextResourceId: string.Empty));

        var classification = await resolver.GetClassificationAsync(
            "WO-074784",
            "53.2116.30.FB",
            "100-03",
            sequence: "19");

        Assert.AreEqual(RequestDisposition.WorkInProcess, classification.Disposition);
        Assert.AreEqual(RequestDisposition.WorkInProcess, classification.ProductDisposition);
        Assert.IsTrue(classification.IsOutsideServiceWork);
    }

    [TestMethod]
    public async Task Service_RequestDispositionResolverTests_GetClassificationAsync_LastSequenceWithOutsideServiceNextResourceIsOutsideServiceWorkInProcess()
    {
        var resolver = Create(
            SequenceRow("19", isLast: false, nextResourceId: "252-GRP"),
            SequenceRow("29", isLast: true, nextResourceId: "OUTSIDE_SERVICE", operationStatus: "R"));

        var classification = await resolver.GetClassificationAsync(
            "WO-074784",
            "53.2116.30.FB",
            "100-03",
            sequence: "29");

        Assert.AreEqual(RequestDisposition.WorkInProcess, classification.Disposition);
        Assert.AreEqual(RequestDisposition.WorkInProcess, classification.ProductDisposition);
        Assert.IsTrue(classification.IsOutsideServiceWork);
    }

    private static RequestDispositionResolver Create(params VisualPartSequencesRow[] sequences)
    {
        var dispositionRow = new VisualDispositionInputRow
        {
            WorkOrderStatus = "R",
            OpenWorkOrderQuantity = 6m,
            FinishedGoodsQuantity = 0m,
            HasOutsideVendorOperation = false,
            ProductCode = "FG_PRESS",
            CommodityCode = "E Stamped Item",
            PartDescription = "Overhd Door",
        };

        return new RequestDispositionResolver(
            new FakeVisualReadFallback<VisualDispositionInputRequest, VisualDispositionInputRow>([dispositionRow]),
            new FakeVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow>(sequences),
            new WipFloorInventoryService(new NonConformingFloorReader(27m)),
            new BuiltInPartClassifications());
    }

    private static VisualPartSequencesRow SequenceRow(
        string sequence,
        bool isLast,
        string nextResourceId,
        string operationStatus = "C") => new()
    {
        Sequence = sequence,
        OperationStatus = operationStatus,
        IsLastOperation = isLast ? 1 : 0,
        NextResourceId = nextResourceId,
        SequenceSource = "OwnPart",
        WorkOrderType = "W",
        WorkOrderBaseId = "WO-074784",
        WorkOrderLotId = "1",
        WorkOrderSplitId = "0",
        WorkOrderSubId = "0",
    };

    private sealed class NonConformingFloorReader(decimal nonConforming) : IReviewedQueueScriptReader
    {
        public Task<IReadOnlyList<Dictionary<string, object?>>?> ExecuteReviewedScriptQueryAsync(
            string reviewedScriptName,
            IReadOnlyDictionary<string, object?> parameters,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Dictionary<string, object?>>?>(
            [
                new Dictionary<string, object?>
                {
                    ["FinishedGoodsFloorQuantity"] = 0m,
                    ["OutsideServiceFloorQuantity"] = 0m,
                    ["NonConformingFloorQuantity"] = nonConforming,
                    ["WipFloorQuantity"] = 0m,
                },
            ]);
    }

    private sealed class BuiltInPartClassifications : IPartClassificationProvider
    {
        public PartClassificationMap Current => PartClassificationMap.BuiltIn;

        public Task<PartClassificationMap> RefreshAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Current);
    }
}
