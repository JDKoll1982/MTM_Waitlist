using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.Services;
using MTM_Waitlist.GenericRequest.ViewModels;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Waitlist.Services;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The values a generic Pickup or Deliver request records under the labels its Item declares, and the two questions
/// the details step asks so a required value is never raised empty (owner direction, 2026-12-07).
/// </summary>
/// <remarks>
/// A work-order request's card cells read the requesting job. A generic request has no job, so the board falls back
/// to the answers the request captured, matched by the declared label — which is why these labels, spelled exactly
/// as the queue's declarations spell them, are what the flow must write.
/// </remarks>
[TestClass]
public sealed class GenericRequestDeclaredAnswersTests
{
    [TestMethod]
    public void Unit_GenericRequestDeclaredAnswersTests_AReturningPickup_CarriesTheCellsItsCardDraws()
    {
        var draft = PartDraft("pickup-fg", RequestPartType.StampedPart);
        draft.SkidCount = "3";

        var answers = GenericRequestDeclaredAnswers.For(draft);

        Assert.AreEqual("12345-01", answers["Part"]);
        Assert.AreEqual("Bracket", answers["Part description"], "the description Visual gave travels with the request");
        Assert.AreEqual("Stamped Part", answers["Part Type"], "the plant's own classification word");
        Assert.AreEqual("12", answers["Quantity remaining"], "the figure the quantity read answered");
        Assert.AreEqual("3", answers["# of Skids"], "the count the details step asked for");
    }

    [TestMethod]
    public void Unit_GenericRequestDeclaredAnswersTests_ACoil_CarriesTheLabelsItsItemDeclares()
    {
        var draft = PartDraft("pickup-coil", RequestPartType.Coil);

        var answers = GenericRequestDeclaredAnswers.For(draft);

        Assert.AreEqual("12345-01", answers["Coil number"], "the coil item declares its part under this label");
        Assert.AreEqual("12", answers["Quantity in house"], "the part-wide figure the read answered");
        Assert.AreEqual("Bracket", answers["Coil description"]);
        Assert.IsFalse(answers.ContainsKey("Part"), "the item does not declare a Part label, so none is written");
    }

    /// <summary>
    /// The wrong-material delivery states the material that should have been there, so under the item's own headings
    /// it is the correct one. The incorrect coil is the job's history, which a generic request does not have, so that
    /// label stays absent rather than carrying the wrong fact under the wrong heading.
    /// </summary>
    [TestMethod]
    public void Unit_GenericRequestDeclaredAnswersTests_AWrongMaterialDelivery_NamesTheCorrectMaterialAndTheReason()
    {
        var draft = PartDraft("deliver-wrong-coil", RequestPartType.Coil);
        draft.Reason = "Wrong gauge loaded";

        var answers = GenericRequestDeclaredAnswers.For(draft);

        Assert.AreEqual("12345-01", answers["Correct coil"]);
        Assert.AreEqual("Wrong gauge loaded", answers["Reason"]);
        Assert.IsFalse(answers.ContainsKey("Coil number"), "the incorrect coil is not something a generic request knows");
    }

    [TestMethod]
    public void Unit_GenericRequestDeclaredAnswersTests_AnItemThePlantDoesNotClassify_CarriesNoPartTypeWord()
    {
        var draft = PartDraft("pickup-wip", RequestPartType.Unknown);

        var answers = GenericRequestDeclaredAnswers.For(draft);

        Assert.AreEqual("12345-01", answers["Part"]);
        Assert.AreEqual("20", answers["Operation sequence"], "the sequence the requester chose is the card's cell");
        Assert.IsFalse(answers.ContainsKey("Part Type"), "nothing classified the part, so no word is invented for it");
    }

    [TestMethod]
    public void Unit_GenericRequestDeclaredAnswersTests_ARequestThatStatesNoPart_WritesNothing()
    {
        var answers = GenericRequestDeclaredAnswers.For(new GenericRequestDraft { ItemCode = "pickup-fg" });

        Assert.AreEqual(0, answers.Count);
    }

    [TestMethod]
    public async Task Unit_GenericRequestDeclaredAnswersTests_TheWrongMaterialReason_IsRequiredBeforeTheStepCanBeLeft()
    {
        var navigator = new StubGenericRequestNavigator();
        navigator.Draft.Category = "Deliver";
        navigator.Draft.ItemCode = "deliver-wrong-coil";
        var viewModel = new GenericRequestDetailsViewModel(new StubGenericRequestStepData(), navigator);

        await viewModel.LoadAsync();

        Assert.IsTrue(viewModel.AsksReason, "the item's declaration marks the reason required");
        Assert.IsFalse(viewModel.AsksSkidCount);
        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null), "a required reason cannot be raised empty");

        viewModel.Reason = "Wrong gauge loaded";

        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null));
        await viewModel.ContinueCommand.ExecuteAsync(null);
        Assert.AreEqual("Wrong gauge loaded", navigator.Draft.Reason);
    }

    [TestMethod]
    public async Task Unit_GenericRequestDeclaredAnswersTests_AReturningPickup_RecordsTheOneFigureAsItsSkidCount()
    {
        var navigator = new StubGenericRequestNavigator();
        navigator.Draft.Category = "Pickup";
        navigator.Draft.ItemCode = "pickup-fg";
        var viewModel = new GenericRequestDetailsViewModel(new StubGenericRequestStepData(), navigator);

        await viewModel.LoadAsync();

        Assert.IsTrue(viewModel.AsksSkidCount, "the card draws the count as one of its two cells");
        Assert.IsFalse(viewModel.AsksReason, "a pickup brings nothing wrong");
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "the figure is optional, so it never blocks the step");

        viewModel.Quantity = 4;
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual("4", navigator.Draft.SkidCount, "the one figure the step asks for is the count the card draws");
        Assert.AreEqual(string.Empty, navigator.Draft.Reason, "a question the item does not ask records nothing");
    }

    private static GenericRequestDraft PartDraft(string itemCode, RequestPartType partType) => new()
    {
        Building = "Expo Drive",
        WorkCenter = "WC-1",
        Category = itemCode.StartsWith("deliver", StringComparison.Ordinal) ? "Deliver" : "Pickup",
        ItemCode = itemCode,
        PartNumber = "12345-01",
        PartDescription = "Bracket",
        PartType = partType,
        Sequence = "20",
        PartStage = GenericRequestPartStage.FinishedGood,
        Quantity = 2,
        QuantityReading = GenericRequestQuantityReading.OnHand(
            12m,
            SequenceSource.VisualOwnPart,
            GenericRequestPartStage.FinishedGood,
            DateTimeOffset.UtcNow),
    };

    /// <summary>
    /// A delivered component stands at no operation, so the item type its card draws is the plant's own Infor Visual
    /// classification of the number, and the figure in house is the part-wide total the delivery still reports
    /// (owner direction, 2026-12-11).
    /// </summary>
    [TestMethod]
    public void Unit_GenericRequestDeclaredAnswersTests_ADeliveredComponent_CarriesTheVisualTypeAndTheFigureInHouse()
    {
        var draft = PartDraft("deliver-component", RequestPartType.StampedPart);
        draft.PartStage = GenericRequestPartStage.Unknown;

        var answers = GenericRequestDeclaredAnswers.For(draft);

        Assert.AreEqual(
            "Stamped Part",
            answers["Item Type"],
            "with no operation behind it, the item type is Visual's classification of the number");
        Assert.AreEqual("12", answers["Total Qty In House"], "and the figure a delivery's part still reports");
        Assert.AreEqual("12345-01", answers["Component"]);
        Assert.AreEqual("Bracket", answers["Part description"], "so the card can show what the part is");

        var fromTheFloor = PartDraft("pickup-component", RequestPartType.StampedPart);
        fromTheFloor.PartStage = GenericRequestPartStage.Wip;

        Assert.AreEqual(
            "WIP",
            GenericRequestDeclaredAnswers.For(fromTheFloor)["Item Type"],
            "the state the floor named outranks the classification when there is one");
    }

    /// <summary>
    /// The raise writes the declared labels onto the queue row itself, which is where the board reads a generic
    /// request's cells from. Proved through the real submitter and the in-memory queue, so what is asserted is the row
    /// the queue actually holds rather than the seam's own record.
    /// </summary>
    [TestMethod]
    public async Task Service_GenericRequestDeclaredAnswersTests_TheRaisedRow_CarriesTheItemsDeclaredLabels()
    {
        var queue = new WaitlistRequestService();
        var data = new GenericRequestLiveStepData(
            new StubWorkCenterCatalogService(),
            new StubNewRequestPickerService(),
            new StubRequestItemConfigurationService(),
            new GenericRequestSubmitter(queue),
            new StubPersonIdentity(),
            new StubEmployeeDirectoryService
            {
                Found = new EmployeeIdentity { EmployeeNumber = "1234", DisplayName = "J. Koll", IsActive = true },
            },
            new StubGenericRequestDieData(),
            new FakeDunnageCatalogueReader(),
            new FakeLuggerArrangementService());

        var draft = PartDraft("pickup-fg", RequestPartType.StampedPart);
        draft.SkidCount = "3";
        draft.PartSource = SequenceSource.WipFloor;

        var result = await data.SubmitAsync(draft);

        Assert.IsTrue(result.IsRaised, result.FailureMessage);

        var recorded = queue.GetActiveRequests().Single();
        Assert.AreEqual("pickup-fg", recorded.Item);

        var answers = recorded.Answers;
        Assert.IsNotNull(answers, "a raised generic request carries its answer set");
        Assert.AreEqual("3", answers["# of Skids"], "the queue's own skid cell carries the count");
        Assert.AreEqual("Bracket", answers["Part description"], "so does its description cell");
        Assert.AreEqual("Stamped Part", answers["Part Type"]);
        Assert.AreEqual(
            "12345-01",
            answers[GenericRequestPartAnswer.PartNumberKey],
            "the machine-readable part answer still rides the same row");
        Assert.AreEqual(
            "WipFloor",
            answers[GenericRequestPartAnswer.PartSourceKey],
            "the system the requester chose the part from is stored beside the part");
    }
}
