using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Mock.Services;

namespace MTM_Waitlist.Tests.Module_Core;

[TestClass]
public sealed class AigaLabelServiceTests
{
    [TestMethod]
    public void Resolve_LastOperation_ChoosesFinishedPartLabel()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("0L4449AAL0R", "Exhaust End Pnl Wldmnt HSB Alum"),
            [Row("99", lastOperation: true)],
            signedInEmployeeNumber: "6229");

        Assert.IsTrue(resolution.IsAvailable);
        Assert.AreEqual(AigaLabelKind.FinishedPart, resolution.Kind);
        Assert.AreEqual("Finished Part Label", resolution.LabelTitle);
        Assert.AreEqual("QF860-1-10 REV B", resolution.Revision);
        Assert.AreEqual("WO-032516/1-0", resolution.WorkOrderDisplay);
        Assert.AreEqual("*0L4449AAL0R*", resolution.PartBarcodeText);
        Assert.AreEqual("*%2WO-032516$1$0$0$99%*", resolution.WorkOrderBarcodeText);
        Assert.AreEqual("*500*", AigaLabelResolution.LoadQtyBarcodeText("500"));
        Assert.AreEqual(string.Empty, resolution.NextOperation);
        Assert.AreEqual(string.Empty, resolution.NextResourceId);
        Assert.AreEqual("6229", resolution.EmployeeNumber);
    }

    [TestMethod]
    public void Resolve_LastOperation_ChoosesFinishedPartLabelRegardlessOfOperationStatus()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("S22919", WorkOrder: "WO-055298", Sequence: "29"),
            [Row("29", lastOperation: true, operationStatus: "U", workOrderBase: "WO-055298")]);

        Assert.IsTrue(resolution.IsAvailable);
        Assert.AreEqual(AigaLabelKind.FinishedPart, resolution.Kind);
        Assert.AreEqual("Finished Part Label", resolution.LabelTitle);
        Assert.AreEqual("QF860-1-10 REV B", resolution.Revision);
        Assert.AreEqual(string.Empty, resolution.NextOperation);
        Assert.AreEqual(string.Empty, resolution.NextResourceId);
    }

    [TestMethod]
    public void Resolve_NextResourceOutsideService_ChoosesInProcessLabelWithOutsideServiceNext()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("S22919", WorkOrder: "WO-055298", Sequence: "10"),
            [Row("10", lastOperation: false, operationStatus: "R", workOrderBase: "WO-055298", nextSequence: "20", nextResourceId: "OUTSIDE_SERVICE")]);

        Assert.AreEqual(AigaLabelKind.InProcessPart, resolution.Kind);
        Assert.AreEqual("20", resolution.NextOperation);
        Assert.AreEqual("OUTSIDE_SERVICE", resolution.NextResourceId);
        Assert.AreEqual(PartProcessKind.OutsideService, PartProcessResolver.Classify(false, "OUTSIDE SERVICE"));
        Assert.AreEqual(PartProcessKind.OutsideService, PartProcessResolver.Classify(false, "OUTSIDE_SERVICE"));
        Assert.AreEqual(PartProcessKind.WorkInProcess, PartProcessResolver.Classify(false, "252-GRP"));
        Assert.AreEqual(PartProcessKind.OutsideService, PartProcessResolver.Classify(true, "OUTSIDE_SERVICE"));
    }

    [TestMethod]
    public void Resolve_LastOperationWithOutsideServiceNextResource_ChoosesInProcessLabel()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("S22919", WorkOrder: "WO-055298", Sequence: "20"),
            [Row("20", lastOperation: true, operationStatus: "R", workOrderBase: "WO-055298", nextResourceId: "OUTSIDE_SERVICE")]);

        Assert.AreEqual(AigaLabelKind.InProcessPart, resolution.Kind);
        Assert.AreEqual("In Process Part Label", resolution.LabelTitle);
        Assert.AreEqual("OUTSIDE_SERVICE", resolution.NextResourceId);
    }

    [TestMethod]
    public void Resolve_EarlierOperation_ChoosesInProcessPartLabelWithNextStep()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("0L4449AAL0R", "Part description"),
            [Row("5", lastOperation: false, nextSequence: "99", nextResourceId: "100-09")]);

        Assert.IsTrue(resolution.IsAvailable);
        Assert.AreEqual(AigaLabelKind.InProcessPart, resolution.Kind);
        Assert.AreEqual("In Process Part Label", resolution.LabelTitle);
        Assert.AreEqual("QF860-1-11 REV B", resolution.Revision);
        Assert.AreEqual("99", resolution.NextOperation);
        Assert.AreEqual("100-09", resolution.NextResourceId);
        Assert.AreEqual("*%2WO-032516$1$0$0$99%*", resolution.WorkOrderBarcodeText);
    }

    [TestMethod]
    public void ReadyMessage_WhenNextValuesAreMissing_OmitsEmptySegments()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("S22919", WorkOrder: "WO-055298", Sequence: "29"),
            [Row("29", lastOperation: true, operationStatus: "U", workOrderBase: "WO-055298")]);

        Assert.AreEqual(
            "Work order WO-055298/1-0 · Operation 29",
            AigaLabelPresentation.ReadyMessage(resolution));
    }

    [TestMethod]
    public void ReadyMessage_WhenNextValuesExist_ShowsTheirValues()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("S22919", WorkOrder: "WO-055298", Sequence: "10"),
            [Row("10", lastOperation: false, operationStatus: "R", workOrderBase: "WO-055298", nextSequence: "29", nextResourceId: "100-1823")]);

        Assert.AreEqual(
            "Work order WO-055298/1-0 · Operation 10 · Next operation 29 · Next resource 100-1823",
            AigaLabelPresentation.ReadyMessage(resolution));
    }

    [TestMethod]
    public void Resolve_PrefersContextSequenceOverVisualFirstRow()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("0L4449AAL0R", Sequence: "99"),
            [
                Row("5", lastOperation: true),
                Row("99", lastOperation: false, nextSequence: "110", nextResourceId: "200-01"),
            ]);

        Assert.AreEqual(AigaLabelKind.InProcessPart, resolution.Kind);
        Assert.AreEqual("99", resolution.Sequence);
        Assert.AreEqual("110", resolution.NextOperation);
    }

    [TestMethod]
    public void Resolve_WhenContextSequenceIsAbsent_UsesFirstVisualResult()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("0L4449AAL0R", Sequence: "77"),
            [
                Row("5", lastOperation: false, nextSequence: "10", nextResourceId: "500-GRP"),
                Row("99", lastOperation: true),
            ]);

        Assert.AreEqual(AigaLabelKind.InProcessPart, resolution.Kind);
        Assert.AreEqual("5", resolution.Sequence);
    }

    [TestMethod]
    public void Resolve_WithContextWorkOrderOnly_UsesThatWorkOrdersRow()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("0L4449AAL0R", WorkOrder: "WO-032516"),
            [
                Row("5", lastOperation: true, workOrderBase: "WO-000001"),
                Row("99", lastOperation: false, workOrderBase: "WO-032516", nextSequence: "110", nextResourceId: "200-01"),
            ]);

        Assert.AreEqual("WO-032516", resolution.WorkOrderBaseId);
        Assert.AreEqual("99", resolution.Sequence);
    }

    [TestMethod]
    public void Resolve_IgnoresCancelledOnlyRows()
    {
        var cancelled = AigaLabelResolver.Resolve(
            new AigaLabelContext("0L4449AAL0R"),
            [Row("5", lastOperation: true, cancelledOnly: 1)]);
        Assert.IsFalse(cancelled.IsAvailable);
        Assert.AreEqual(AigaLabelUnavailableReason.NoConnectedOperation, cancelled.UnavailableReason);

        var usable = AigaLabelResolver.Resolve(
            new AigaLabelContext("0L4449AAL0R"),
            [
                Row("5", lastOperation: true, cancelledOnly: 1),
                Row("99", lastOperation: true),
            ]);
        Assert.IsTrue(usable.IsAvailable);
        Assert.AreEqual("99", usable.Sequence);
    }

    [TestMethod]
    public void Resolve_ReportsUnavailableReasonsWithoutThrowing()
    {
        var noPart = AigaLabelResolver.Resolve(new AigaLabelContext(" "), [Row("99", lastOperation: true)]);
        Assert.AreEqual(AigaLabelUnavailableReason.NoPart, noPart.UnavailableReason);

        var noOperation = AigaLabelResolver.Resolve(new AigaLabelContext("0L4449AAL0R"), []);
        Assert.AreEqual(AigaLabelUnavailableReason.NoConnectedOperation, noOperation.UnavailableReason);

        var noWorkOrder = AigaLabelResolver.Resolve(
            new AigaLabelContext("0L4449AAL0R"),
            [Row("99", lastOperation: true, workOrderBase: "")]);
        Assert.AreEqual(AigaLabelUnavailableReason.NoWorkOrder, noWorkOrder.UnavailableReason);
    }

    [TestMethod]
    public void Resolve_WhenContextDescriptionIsBlank_UsesResolvedDescription()
    {
        var resolution = AigaLabelResolver.Resolve(
            new AigaLabelContext("0L4449AAL0R"),
            [Row("99", lastOperation: true)],
            resolvedDescription: "Exhaust End Pnl Wldmnt HSB Alum");

        Assert.AreEqual("Exhaust End Pnl Wldmnt HSB Alum", resolution.PartDescription);
    }

    [TestMethod]
    public void PromptRules_RequirePositiveWholeLoadQuantityAndEmployeeId()
    {
        Assert.AreEqual(
            AigaLabelPromptError.LoadQtyRequired,
            AigaLabelPromptRules.Validate(" ", "6229", out _));
        Assert.AreEqual(
            AigaLabelPromptError.LoadQtyInvalid,
            AigaLabelPromptRules.Validate("0", "6229", out _));
        Assert.AreEqual(
            AigaLabelPromptError.LoadQtyInvalid,
            AigaLabelPromptRules.Validate("1.5", "6229", out _));
        Assert.AreEqual(
            AigaLabelPromptError.LoadQtyInvalid,
            AigaLabelPromptRules.Validate("-5", "6229", out _));
        Assert.AreEqual(
            AigaLabelPromptError.EmployeeRequired,
            AigaLabelPromptRules.Validate("500", " ", out _));
        Assert.AreEqual(
            AigaLabelPromptError.None,
            AigaLabelPromptRules.Validate("500", "6229", out var parsed));
        Assert.AreEqual(500, parsed);
    }

    [TestMethod]
    public void ShapeCatalog_PartSequences_CarriesWorkOrderKeyAndNextStepColumns()
    {
        var shape = VisualReadShapeCatalog.Create().Single(shape => shape.Key == "part_sequences");
        var names = shape.OutputColumns.Select(column => column.Name).ToHashSet(StringComparer.Ordinal);

        foreach (var expected in new[]
        {
            "WorkOrderType", "WorkOrderBaseId", "WorkOrderLotId", "WorkOrderSplitId", "WorkOrderSubId",
            "NextSequence", "NextResourceId",
        })
        {
            Assert.IsTrue(names.Contains(expected), $"shape 10 must project {expected}");
        }
    }

    private static AigaLabelSequenceCandidate Row(
        string sequence,
        bool lastOperation,
        string workOrderBase = "WO-032516",
        string nextSequence = "",
        string nextResourceId = "",
        int cancelledOnly = 0,
        string operationStatus = "C") => new()
        {
            Sequence = sequence,
            OperationStatus = operationStatus,
            IsLastOperation = lastOperation,
            CancelledOnly = cancelledOnly,
            WorkOrderType = "W",
            WorkOrderBaseId = workOrderBase,
            WorkOrderLotId = "1",
            WorkOrderSplitId = "0",
            WorkOrderSubId = "0",
            NextSequence = nextSequence,
            NextResourceId = nextResourceId,
        };
}
