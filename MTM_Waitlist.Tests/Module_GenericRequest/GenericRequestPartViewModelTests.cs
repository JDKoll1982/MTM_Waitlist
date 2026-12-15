using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.ViewModels;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The part step refuses what it cannot prove, clears what a part change invalidates, and will not advance without
/// an answered quantity (017-generic-wc-stated-part FR-002, FR-003, FR-007, FR-008, FR-017).
/// </summary>
[TestClass]
public sealed class GenericRequestPartViewModelTests
{
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_ATypedNumberNeitherSystemKnowsIsRefused()
    {
        var (viewModel, _) = Create(completions: []);

        viewModel.SearchText = "ZZZ-NOT-A-PART";
        await viewModel.SearchAsync();
        viewModel.RefuseTypedNumber();

        Assert.IsTrue(viewModel.HasNoMatch, "the refusal has to be visible to the requester");
        Assert.AreEqual(0, viewModel.Completions.Count);
        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null));
    }

    /// <summary>
    /// A part card names no operation, so the step states the part alone: the figure is read across the whole part
    /// and the click is the whole answer, because nothing asks for a sequence any more (owner direction,
    /// 2026-12-07).
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_APartCardOnAPickup_StatesThePartAloneAndLeavesTheStep()
    {
        var partCard = new GenericRequestPartOption("100-AAA", "Bracket", SequenceSource.VisualOwnPart);
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[partCard],
            partWideReading: GenericRequestQuantityReading.OnHand(31m, SequenceSource.VisualOwnPart, GenericRequestPartStage.Unknown, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";

        await viewModel.LoadAsync();
        await viewModel.SelectPartFromItemAsync(partCard);

        Assert.AreEqual(string.Empty, navigator.Draft.Sequence, "a part card states no sequence");
        Assert.IsNotNull(viewModel.QuantityReading, "the figure is read across the whole part");
        Assert.AreEqual(1, navigator.Visited.Count, "the click answered the step");
        Assert.IsFalse(viewModel.ShowsContinue, "no question is left, so no button is needed beside the cards");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AcceptingAFloorCard_StatesItsOperationAsTheSequence()
    {
        // A sequence and an operation are the same thing in this flow, so the floor's card that names one states both
        // the part and the sequence. It is the only place a sequence comes from now that the step asks for none.
        var floorCard = new GenericRequestPartOption("200-BBB", "CNC LATHE", SequenceSource.WipFloor, Operation: "20", QuantityOnHand: 5m);
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floorCard],
            reading: GenericRequestQuantityReading.OnHand(5m, SequenceSource.WipFloor, GenericRequestPartStage.Wip, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";
        navigator.Draft.PartSystem = GenericRequestPartSystem.Wip;

        await viewModel.LoadAsync();
        await viewModel.SelectPartFromItemAsync(floorCard);

        Assert.AreEqual("200-BBB", navigator.Draft.PartNumber);
        Assert.AreEqual("20", navigator.Draft.Sequence, "the card's operation is the sequence the request records");
        Assert.AreEqual("WipFloor", navigator.Draft.SequenceSource, "and the floor is where that sequence came from");
        Assert.AreEqual(SequenceSource.WipFloor, navigator.Draft.PartSource, "and the part came from the floor column");
        Assert.IsNotNull(viewModel.QuantityReading, "and the quantity is read at that operation straight away");
    }

    /// <summary>
    /// A delivery states no sequence, so the floor card records no sequence source — the part's own source is still
    /// the column it was clicked in, and the quantity read answering the other system does not change that.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_ADeliveryFloorCard_KeepsTheFloorAsItsPartSource()
    {
        var floorCard = new GenericRequestPartOption("200-BBB", "CNC LATHE", SequenceSource.WipFloor, Operation: "20", QuantityOnHand: 5m);
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floorCard],
            reading: GenericRequestQuantityReading.OnHand(7m, SequenceSource.VisualOwnPart, GenericRequestPartStage.Unknown, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Deliver";

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(floorCard);

        Assert.AreEqual(SequenceSource.WipFloor, navigator.Draft.PartSource, "the part came from the floor column");
        Assert.AreEqual(string.Empty, navigator.Draft.Sequence, "a delivery records no sequence");
        Assert.AreEqual(string.Empty, navigator.Draft.SequenceSource);
    }

    /// <summary>
    /// A Visual part whose quantity happens to be answered by the floor is still a Visual part, because the requester
    /// picked it from the part master's column.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AVisualPartTheFloorAlsoHolds_KeepsVisualAsItsPartSource()
    {
        var partCard = new GenericRequestPartOption("100-AAA", "Bracket", SequenceSource.VisualOwnPart);
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[partCard],
            partWideReading: GenericRequestQuantityReading.OnHand(7m, SequenceSource.WipFloor, GenericRequestPartStage.Unknown, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Deliver";

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(partCard);

        Assert.AreEqual(SequenceSource.VisualOwnPart, navigator.Draft.PartSource, "the part came from the Visual column");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AcceptingAPartLevelCard_WithdrawsAFloorCardsOperation()
    {
        var floorCard = new GenericRequestPartOption("200-BBB", "CNC LATHE", SequenceSource.WipFloor, Operation: "20", QuantityOnHand: 5m);
        var partCard = Part("200-BBB");
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floorCard, partCard],
            reading: GenericRequestQuantityReading.OnHand(5m, SequenceSource.WipFloor, GenericRequestPartStage.Wip, DateTimeOffset.UtcNow),
            partWideReading: GenericRequestQuantityReading.OnHand(7m, SequenceSource.VisualOwnPart, GenericRequestPartStage.Unknown, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";
        navigator.Draft.PartSystem = GenericRequestPartSystem.Wip;

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(floorCard);
        await viewModel.AcceptPartAsync(partCard);

        Assert.AreEqual(string.Empty, navigator.Draft.Sequence, "the card just accepted names no operation");
        Assert.AreEqual(7m, viewModel.QuantityReading?.Figure, "and its figure is the part-wide one");
    }

    /// <summary>
    /// A floor card names the part and the operation, so clicking it is the whole answer: the step leaves and no
    /// Continue button is drawn beside the cards, because the click already did what the button would do
    /// (owner direction, 2026-12-07).
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_TheFloorCardThatAnswersTheStep_LeavesItWithoutAContinueButton()
    {
        var floorCard = new GenericRequestPartOption("200-BBB", "CNC LATHE", SequenceSource.WipFloor, Operation: "20", QuantityOnHand: 5m);
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floorCard],

            reading: GenericRequestQuantityReading.OnHand(5m, SequenceSource.WipFloor, GenericRequestPartStage.Wip, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";
        navigator.Draft.PartSystem = GenericRequestPartSystem.Wip;

        await viewModel.LoadAsync();
        await viewModel.SelectPartFromItemAsync(floorCard);

        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "the card answered the step");
        Assert.AreEqual(1, navigator.Visited.Count, "the click left the step rather than waiting to be confirmed");
        Assert.AreNotEqual(GenericRequestStep.Part, navigator.CurrentStep);
        Assert.IsFalse(viewModel.ShowsContinue, "no Continue button is needed beside a card that leaves the step");
    }

    /// <summary>
    /// A part-level card answers the part and nothing else on a pickup, so its sequence card is the click that
    /// leaves: the part card on its own does not advance, and the step stays for the sequence to be chosen.
    /// </summary>
    /// <summary>
    /// A part-level card also answers a pickup now that no sequence is asked for: the click states the part, the
    /// figure is read across the whole part, and the step leaves without a second choice to make.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_ThePartCardThatAnswersAPickup_LeavesIt()
    {
        var partCard = new GenericRequestPartOption("100-AAA", "Bracket", SequenceSource.VisualOwnPart);
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[partCard],
            partWideReading: GenericRequestQuantityReading.OnHand(5m, SequenceSource.VisualOwnPart, GenericRequestPartStage.Unknown, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";

        await viewModel.LoadAsync();
        await viewModel.SelectPartFromItemAsync(partCard);

        Assert.AreEqual(1, navigator.Visited.Count, "the part card answered the step");
        Assert.AreNotEqual(GenericRequestStep.Part, navigator.CurrentStep);
    }

    /// <summary>
    /// The product's state is no longer a question on the step, so nothing holds it open: the card clicked is the
    /// whole answer and the click leaves the step instead of waiting at a Continue button (owner direction,
    /// 2026-12-11).
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AProductPart_LeavesOnTheClickThatStatesIt()
    {
        var product = StampedPart("100-AAA");
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[product],
            partWideReading: GenericRequestQuantityReading.OnHand(5m, SequenceSource.VisualOwnPart, GenericRequestPartStage.Unknown, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";

        await viewModel.LoadAsync();
        await viewModel.SelectPartFromItemAsync(product);

        Assert.IsFalse(viewModel.ShowsContinue, "no question is left on screen, so no button is needed");
        Assert.AreEqual(1, navigator.Visited.Count, "the click answered the step");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_ChangingThePartClearsTheSequenceAndTheReading()
    {
        var floorCard = new GenericRequestPartOption("100-AAA", "Bracket", SequenceSource.WipFloor, Operation: "20", QuantityOnHand: 5m);
        var another = Part("200-BBB");
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floorCard, another],
            reading: GenericRequestQuantityReading.OnHand(5m, SequenceSource.WipFloor, GenericRequestPartStage.Wip, DateTimeOffset.UtcNow),
            partWideReading: GenericRequestQuantityReading.OnHand(7m, SequenceSource.VisualOwnPart, GenericRequestPartStage.Unknown, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(floorCard);

        Assert.AreEqual(5m, viewModel.QuantityReading?.Figure);

        await viewModel.AcceptPartAsync(another);

        Assert.AreEqual(7m, viewModel.QuantityReading?.Figure, "a different part must not keep the previous reading");
        Assert.AreEqual(string.Empty, navigator.Draft.Sequence);
        Assert.AreEqual(string.Empty, navigator.Draft.SequenceSource);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AFigureOfZeroStillLetsTheRequestGoOn()
    {
        var partCard = new GenericRequestPartOption("100-AAA", "Bracket", SequenceSource.VisualOwnPart);
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[partCard],
            partWideReading: GenericRequestQuantityReading.OnHand(0m, SequenceSource.VisualOwnPart, GenericRequestPartStage.Unknown, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(partCard);

        Assert.IsTrue(viewModel.HasNothingOnHand, "nothing on hand warns");
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "and does not block the request");

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(0m, navigator.Draft.QuantityReading?.Figure);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AnOutsideServiceOperationIsOutsideServiceAndSaysWhereThePartGoesNext()
    {
        var floorCard = StampedPart("100-AAA") with
        {
            Description = "CNC LATHE",
            Source = SequenceSource.WipFloor,
            Operation = "90",
            QuantityOnHand = 5m,
        };
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floorCard],
            reading: GenericRequestQuantityReading.OnHand(
                12m,
                SequenceSource.WipFloor,
                GenericRequestPartStage.OutsideService,
                DateTimeOffset.UtcNow,
                "Outside Service"));
        navigator.Draft.Category = "Pickup";

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(floorCard);

        Assert.AreEqual("GenericRequest_Part_Stage_OutsideService.Content", viewModel.StageLabel, "the step says outside service");
        Assert.IsTrue(viewModel.HasNextResource, "the WIP tag's next-resource line is shown");
        Assert.AreEqual("Outside Service", viewModel.NextResourceDisplay);
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null));

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(GenericRequestPartStage.OutsideService, navigator.Draft.PartStage);
        Assert.AreEqual("pickup-outside-service", navigator.Draft.ItemCode);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AWorkInProcessSequenceRecordsTheWorkInProcessPickup()
    {
        var floorCard = StampedPart("100-AAA") with
        {
            Description = "CNC LATHE",
            Source = SequenceSource.WipFloor,
            Operation = "20",
            QuantityOnHand = 5m,
        };
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floorCard],
            reading: GenericRequestQuantityReading.OnHand(
                5m,
                SequenceSource.WipFloor,
                GenericRequestPartStage.Wip,
                DateTimeOffset.UtcNow,
                "Press Room"));
        navigator.Draft.Category = "Pickup";

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(floorCard);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(GenericRequestPartStage.Wip, navigator.Draft.PartStage);
        Assert.AreEqual("pickup-wip", navigator.Draft.ItemCode);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AnUnreadQuantityKeepsTheStep()
    {
        var floorCard = new GenericRequestPartOption("100-AAA", "CNC LATHE", SequenceSource.WipFloor, Operation: "20", QuantityOnHand: 5m);
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floorCard],
            reading: GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(floorCard);

        Assert.IsTrue(viewModel.IsQuantityUnavailable);
        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null));
        Assert.IsTrue(viewModel.ShowsContinue, "the failed read has its own retry, so the button is the way on");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_TheDraftKeepsThePartSequenceAndSource()
    {
        var floorCard = new GenericRequestPartOption("100-AAA", "CNC LATHE", SequenceSource.WipFloor, Operation: "20", QuantityOnHand: 5m);
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floorCard],
            reading: GenericRequestQuantityReading.OnHand(4m, SequenceSource.WipFloor, GenericRequestPartStage.Wip, DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(floorCard);

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual("100-AAA", navigator.Draft.PartNumber);
        Assert.AreEqual("20", navigator.Draft.Sequence);
        Assert.AreEqual("WipFloor", navigator.Draft.SequenceSource);
        Assert.IsTrue(navigator.Visited.Count > 0, "an answered step advances");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AHalfTypedNumberThatMatchesNothingKeepsTheBoxUsable()
    {
        var (viewModel, _) = Create(completions: []);

        viewModel.SearchText = "A0003";
        await viewModel.SearchAsync();

        Assert.AreEqual(
            GenericRequestPresentation.Populated,
            viewModel.Presentation,
            "a term nobody matches yet must not collapse the step, or the requester cannot finish typing");
        Assert.AreEqual(0, viewModel.Completions.Count);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AnEarlierReadCannotOverwriteTheNewerOne()
    {
        var stalled = new TaskCompletionSource<GenericRequestStepResult<GenericRequestPartOption>>();

        var data = new StubPartData
        {
            CompletionsFactory = term => term == "A0"
                ? stalled.Task
                : Task.FromResult(GenericRequestStepResult<GenericRequestPartOption>.Populated(
                    (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[Part("A0003")],
                    DateTimeOffset.UtcNow)),
        };

        var viewModel = new GenericRequestPartViewModel(data, new StubGenericRequestNavigator(), new StubPartClassificationProvider());

        viewModel.SearchText = "A0";
        var older = viewModel.SearchAsync();

        viewModel.SearchText = "A0003";
        await viewModel.SearchAsync();

        stalled.SetResult(GenericRequestStepResult<GenericRequestPartOption>.Empty(DateTimeOffset.UtcNow));
        await older;

        Assert.AreEqual(1, viewModel.Completions.Count, "the newest term's suggestions are the ones on screen");
        Assert.AreEqual("A0003", viewModel.Completions[0].PartNumber);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_EditingTheTermWithdrawsTheAcceptedPart()
    {
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[Part("100-AAA")],

            reading: GenericRequestQuantityReading.OnHand(5m, SequenceSource.WipFloor, GenericRequestPartStage.Wip, DateTimeOffset.UtcNow));

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(Part("100-AAA"));

        viewModel.SearchText = "100-AA";

        Assert.IsNull(viewModel.AcceptedPart, "a term that no longer names the part un-states it");
        Assert.IsNull(viewModel.QuantityReading);
        Assert.AreEqual(string.Empty, navigator.Draft.PartNumber);
        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null));
    }

    [TestMethod]
    public void Audit_GenericRequestPartViewModelTests_ACompletionShowsItsPartNumberAnywhereItsTextIsFilledIn()
    {
        // A suggestion box fills its text from the item, and the record's own shape is not a part number. The
        // control is told which member to read, and this is the fallback underneath that.
        Assert.AreEqual("100-AAA", Part("100-AAA").ToString());
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_ACoilStatesThePartAloneAndShowsWhatIsOnHand()
    {
        var coil = Coil("MMC0000658") with { Description = "Coil, 10Ga X 6.000" };
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[coil],

            partWideReading: GenericRequestQuantityReading.OnHand(
                4998.7m,
                SequenceSource.VisualOwnPart,
                GenericRequestPartStage.Unknown,
                DateTimeOffset.UtcNow));

        await viewModel.LoadAsync();
        navigator.Draft.RequiresPart = true;
        navigator.Draft.ItemCode = "pickup-coil";
        await viewModel.AcceptPartAsync(coil);

        Assert.IsTrue(viewModel.IsCoilOrFlatstock, "the plant classifies this commodity code as coil stock");
        Assert.AreEqual("4999", viewModel.DetailQuantityOnHand, "the whole-part figure is rounded up");
        Assert.AreEqual("Coil, 10Ga X 6.000", viewModel.DetailDescription);
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "the part alone answers a coil");

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(string.Empty, navigator.Draft.Sequence, "a coil request records no sequence");
        Assert.AreEqual(
            GenericRequestStep.Summary,
            navigator.CurrentStep,
            "a coil has nothing for the details page to ask, so it goes straight to the review");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AFailedPartWideReadKeepsACoilOnTheStep()
    {
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[Flatstock("MMF0005511")],
            partWideReading: GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow));

        await viewModel.LoadAsync();
        navigator.Draft.ItemCode = "deliver-flatstock";
        await viewModel.AcceptPartAsync(Flatstock("MMF0005511"));

        Assert.IsTrue(viewModel.IsCoilOrFlatstock, "the plant classifies this commodity code as flatstock");
        Assert.IsFalse(
            viewModel.ContinueCommand.CanExecute(null),
            "the step does not advance on a quantity nobody answered");
        Assert.AreEqual(0, navigator.Visited.Count);
    }

    [TestMethod]
    [DataRow("pickup-coil", DisplayName = "the Pickup coil-and-flatstock item")]
    [DataRow("deliver-coil", DisplayName = "the Deliver coil item")]
    [DataRow("deliver-flatstock", DisplayName = "the Deliver flatstock item")]
    public async Task Audit_GenericRequestPartViewModelTests_ACoilOrFlatstockItemOffersOnlyCoilAndFlatstockParts(string itemCode)
    {
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[
                Coil("MMC0000658"),
                Flatstock("MMF0005511"),
                Part("100-AAA")]);
        navigator.Draft.ItemCode = itemCode;
        viewModel.SearchText = "MM";

        await viewModel.SearchAsync();

        CollectionAssert.AreEqual(
            new[] { "MMC0000658", "MMF0005511" },
            viewModel.Completions.Select(option => option.PartNumber).ToArray(),
            "a coil or flatstock request is only ever about a coil or a flatstock");
    }

    [TestMethod]
    [DataRow("pickup-fg", DisplayName = "a finished-good pickup")]
    [DataRow("pickup-ncm", DisplayName = "a non-conforming pickup")]
    [DataRow("pickup-wip", DisplayName = "a work-in-process pickup")]
    [DataRow("pickup-outside-service", DisplayName = "an outside-service pickup")]
    public async Task Audit_GenericRequestPartViewModelTests_EveryOtherItemOffersNoCoilOrFlatstockPart(string itemCode)
    {
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[
                Coil("MMC0000658"),
                Flatstock("MMF0005511"),
                Part("100-AAA")]);
        navigator.Draft.ItemCode = itemCode;
        viewModel.SearchText = "MM";

        await viewModel.SearchAsync();

        CollectionAssert.AreEqual(
            new[] { "100-AAA" },
            viewModel.Completions.Select(option => option.PartNumber).ToArray(),
            "only the coil and flatstock items are about a coil or a flatstock");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AItemThatIsNotAboutACoilOrFlatstockCannotAcceptOne()
    {
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[Part("100-AAA")]);
        navigator.Draft.ItemCode = "pickup-fg";

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(Coil("MMC0000658"));

        Assert.IsNull(viewModel.AcceptedPart, "a part the item cannot be about is never accepted");
        Assert.AreEqual(string.Empty, navigator.Draft.PartNumber);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_TheInventoriedGoodsCardRecordsTheCoilThePlantSees()
    {
        // The card named no item, so the part step names it: a coil on a Pickup request is the catalogue's merged
        // coil-or-flatstock item, which is the item the old per-material card raised.
        var coil = Coil("MMC0000658");
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[coil],
            partWideReading: GenericRequestQuantityReading.OnHand(
                12m,
                SequenceSource.VisualOwnPart,
                GenericRequestPartStage.Unknown,
                DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";
        navigator.Draft.RequiresPart = true;
        navigator.Draft.PartSystem = GenericRequestPartSystem.Visual;

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(coil);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual("pickup-coil", navigator.Draft.ItemCode);
        Assert.AreEqual(RequestPartType.Coil, navigator.Draft.PartType);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_TheInventoriedGoodsCardRecordsTheComponentThePlantSees()
    {
        var stamped = StampedPart("100-AAA");
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[stamped],

            partWideReading: GenericRequestQuantityReading.OnHand(
                5m,
                SequenceSource.VisualOwnPart,
                GenericRequestPartStage.Unknown,
                DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";
        navigator.Draft.RequiresPart = true;
        navigator.Draft.PartSystem = GenericRequestPartSystem.Visual;

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(stamped);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(
            "pickup-fg",
            navigator.Draft.ItemCode,
            "a stamped part is the product the job makes, so the finished-product item is the one it becomes");
        Assert.AreEqual(RequestPartType.StampedPart, navigator.Draft.PartType);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_TheDeliverCardNamesTheMaterialItIs()
    {
        var flatstock = Flatstock("MMF0005511");
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[flatstock],
            partWideReading: GenericRequestQuantityReading.OnHand(
                40m,
                SequenceSource.VisualOwnPart,
                GenericRequestPartStage.Unknown,
                DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Deliver";
        navigator.Draft.RequiresPart = true;

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(flatstock);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(
            "deliver-flatstock",
            navigator.Draft.ItemCode,
            "Deliver names the two materials separately, so a flatstock becomes its own item");
    }

    /// <summary>
    /// A delivery states where a part goes and not where it stands, so the step never waits for a quantity — but the
    /// read still happens, because the card draws how much of the part is in house and that is the same fact a
    /// pickup's card shows (owner direction, 2026-12-11).
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_ADeliveryPartCard_ReadsTheTotalInHouseWithoutWaitingOnIt()
    {
        // A component is not stock the step waits on in any category, which is what makes it the case this pins.
        var part = Part("100-AAA");

        var (reading, readingNavigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[part],
            partWideReading: GenericRequestQuantityReading.OnHand(
                40m,
                SequenceSource.VisualOwnPart,
                GenericRequestPartStage.Unknown,
                DateTimeOffset.UtcNow));
        readingNavigator.Draft.Category = "Deliver";
        readingNavigator.Draft.RequiresPart = true;

        await reading.LoadAsync();
        await reading.AcceptPartAsync(part);

        Assert.AreEqual(
            40m,
            reading.QuantityReading?.Figure,
            "the delivery's card draws the figure the part-wide read answered");
        Assert.IsTrue(reading.ContinueCommand.CanExecute(null), "and a delivery never waits on that figure");
        Assert.AreEqual("40", reading.DetailQuantityOnHand, "the figure is drawn as a whole number");

        await reading.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(
            40m,
            readingNavigator.Draft.QuantityReading?.Figure,
            "the request records it, so the card can draw the total in house");

        var (failed, failedNavigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[part],
            partWideReading: GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow));
        failedNavigator.Draft.Category = "Deliver";
        failedNavigator.Draft.RequiresPart = true;

        await failed.LoadAsync();
        await failed.AcceptPartAsync(part);

        Assert.IsTrue(
            failed.ContinueCommand.CanExecute(null),
            "a read that failed does not hold a delivery at the step, because the figure is not what it is for");
    }

    /// <summary>
    /// A floor card's own description is the operation's name — where the part stands — so the request records the
    /// part master's description instead, and nothing at all when the part master had no word for the number. The
    /// press's name in a part-description cell is the defect this pins (owner report, 2026-12-11).
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AFloorCardsPartDescriptionIsThePartsNotTheOperations()
    {
        const string PartNumber = "21-28841-007";

        var visual = new MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption(
            PartNumber,
            "Bracket-Mntg, Clad Bmpr, LH",
            SequenceSource.VisualOwnPart);
        var floor = new MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption(
            PartNumber,
            "Press Room 330 Ton Stamtec",
            SequenceSource.WipFloor,
            Operation: "40");

        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[visual, floor],
            reading: GenericRequestQuantityReading.OnHand(
                2m,
                SequenceSource.WipFloor,
                GenericRequestPartStage.Wip,
                DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";
        navigator.Draft.ItemCode = "pickup-component";

        await viewModel.LoadAsync();
        viewModel.SearchText = PartNumber;
        await viewModel.SearchAsync();
        await viewModel.AcceptPartAsync(floor);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual("40", navigator.Draft.Sequence, "the floor card still states the operation it stands at");
        Assert.AreEqual(
            "Bracket-Mntg, Clad Bmpr, LH",
            navigator.Draft.PartDescription,
            "the part's own description is what the request records");

        var (withoutThePartMaster, unknown) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floor],
            reading: GenericRequestQuantityReading.OnHand(
                2m,
                SequenceSource.WipFloor,
                GenericRequestPartStage.Wip,
                DateTimeOffset.UtcNow));
        unknown.Draft.Category = "Pickup";
        unknown.Draft.ItemCode = "pickup-component";

        await withoutThePartMaster.LoadAsync();
        withoutThePartMaster.SearchText = PartNumber;
        await withoutThePartMaster.SearchAsync();
        await withoutThePartMaster.AcceptPartAsync(floor);
        await withoutThePartMaster.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(
            string.Empty,
            unknown.Draft.PartDescription,
            "a part master that answered nothing leaves the description blank rather than naming the press");
    }

    /// <summary>
    /// The one part card reaches every material: the plant's classification of the number, not the card, chooses the
    /// stored item.
    /// </summary>
    [TestMethod]
    [DataRow("MMC0000658", "M Matl Coil", "pickup-coil", DisplayName = "a coil becomes the material item")]
    [DataRow("100-AAA", "", "pickup-component", DisplayName = "anything else becomes the component item")]
    public async Task Audit_GenericRequestPartViewModelTests_ThePartCardReachesEveryMaterial(
        string partNumber,
        string commodityCode,
        string expectedItemCode)
    {
        var part = Part(partNumber, commodityCode: commodityCode);
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[part],
            partWideReading: GenericRequestQuantityReading.OnHand(
                40m,
                SequenceSource.VisualOwnPart,
                GenericRequestPartStage.Unknown,
                DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";
        navigator.Draft.RequiresPart = true;

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(part);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(expectedItemCode, navigator.Draft.ItemCode);
    }

    /// <summary>
    /// A product stated on the part card lands on the product item the thing card's own route would have chosen, so the
    /// two ways to a product agree instead of competing.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AProductStatedOnThePartCardRecordsTheFinishedProductItem()
    {
        var stamped = StampedPart("100-AAA");
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[stamped],

            partWideReading: GenericRequestQuantityReading.OnHand(
                10m,
                SequenceSource.VisualOwnPart,
                GenericRequestPartStage.Unknown,
                DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";
        navigator.Draft.RequiresPart = true;

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(stamped);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual("pickup-fg", navigator.Draft.ItemCode);
    }

    /// <summary>
    /// The wrong-material correction is a question on the part page, not a card on the item step: Deliver keeps both
    /// wrong-material items, and the answer selects between them.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_TheWrongMaterialAnswerNamesTheWrongMaterialItem()
    {
        var coil = Coil("MMC0000658");
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[coil],
            partWideReading: GenericRequestQuantityReading.OnHand(
                40m,
                SequenceSource.VisualOwnPart,
                GenericRequestPartStage.Unknown,
                DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Deliver";
        navigator.Draft.RequiresPart = true;

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(coil);

        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Visible,
            viewModel.WrongMaterialVisibility,
            "a delivered material is the only thing the question applies to");

        viewModel.IsWrongMaterial = true;
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual("deliver-wrong-coil", navigator.Draft.ItemCode);
        Assert.IsTrue(navigator.Draft.IsWrongMaterial);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_TheWrongMaterialQuestion_IsNotAskedOfAPickupOrAProduct()
    {
        var coil = Coil("MMC0000658");
        var (viewModel, navigator) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[coil],
            partWideReading: GenericRequestQuantityReading.OnHand(
                40m,
                SequenceSource.VisualOwnPart,
                GenericRequestPartStage.Unknown,
                DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";
        navigator.Draft.RequiresPart = true;

        await viewModel.LoadAsync();
        await viewModel.AcceptPartAsync(coil);

        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Collapsed,
            viewModel.WrongMaterialVisibility,
            "Pickup has no wrong-material item, so the question would have nowhere to go");
    }

    /// <summary>
    /// A system that answered with no part keeps no column, so the other system's cards take the whole width — while
    /// a system that could not answer keeps its column, because its own failure and retry belong there (owner
    /// direction, 2026-12-07).
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_ASystemWithNoPartGivesItsHalfToTheOther()
    {
        var (visualOnly, _) = Create(completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[Part("100-AAA")]);

        await visualOnly.LoadAsync();
        visualOnly.NoteTypedTerm("100");
        await visualOnly.SearchOnFocusLostAsync();

        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Collapsed,
            visualOnly.WipColumnVisibility,
            "the floor answered with no part, so its column is not drawn");
        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Visible,
            visualOnly.VisualColumnVisibility,
            "and Infor Visual's is");
        Assert.AreEqual(0, visualOnly.VisualColumnIndex, "which starts at the left");
        Assert.AreEqual(2, visualOnly.VisualColumnSpan, "and takes both columns' width");

        var floorCard = new GenericRequestPartOption("200-BBB", "CNC LATHE", SequenceSource.WipFloor, Operation: "20", QuantityOnHand: 5m);
        var (floorOnly, _) = Create(completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[floorCard]);

        await floorOnly.LoadAsync();
        floorOnly.NoteTypedTerm("200");
        await floorOnly.SearchOnFocusLostAsync();

        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Collapsed,
            floorOnly.VisualColumnVisibility,
            "Infor Visual answered with no part, so its column is not drawn");
        Assert.AreEqual(0, floorOnly.WipColumnIndex, "the floor's column takes the left, which is the only place left");
        Assert.AreEqual(2, floorOnly.WipColumnSpan, "and the whole width");
    }

    /// <summary>
    /// A read that failed is not an empty answer: the column stays so its own failure and retry can be read there,
    /// while a search that answered with nothing on either side draws no column at all.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AFailedReadKeepsItsColumnAndAnEmptyAnswerDrawsNone()
    {
        var (failed, _) = Create(
            completions: [],
            answer: GenericRequestStepResult<GenericRequestPartOption>.Unavailable(DateTimeOffset.UtcNow));

        await failed.LoadAsync();
        failed.NoteTypedTerm("100");
        await failed.SearchOnFocusLostAsync();

        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Visible,
            failed.VisualColumnVisibility,
            "a failed read keeps its column so the retry is drawn where the failure is");
        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Visible,
            failed.WipColumnVisibility,
            "and so does the floor's");

        var (empty, _) = Create(completions: []);

        await empty.LoadAsync();
        empty.NoteTypedTerm("100");
        await empty.SearchOnFocusLostAsync();

        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Collapsed,
            empty.CompletionsVisibility,
            "a search that answered with nothing on either side draws no column, and says the term matched nothing");
        Assert.IsTrue(empty.HasNoMatch);
    }

    /// <summary>
    /// A row the supplying system holds none of is kept out of the list unless the stock box asks for it: a part
    /// nobody can collect is noise to someone reading the list on the floor. Turning the box on shows the same answer
    /// without asking the plant again, and makes the row acceptable at the same moment it becomes visible.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_PartsWithNoStock_AreShownOnlyWhenTheStockBoxAsks()
    {
        var inStock = Part("100-AAA");
        var noStock = new GenericRequestPartOption("100-BBB", "Bracket", SequenceSource.VisualOwnPart, QuantityOnHand: 0m);
        var (viewModel, _) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])[inStock, noStock]);

        await viewModel.LoadAsync();
        viewModel.NoteTypedTerm("100");
        await viewModel.SearchOnFocusLostAsync();

        Assert.AreEqual(1, viewModel.VisualCompletions.Count, "the part with stock is the only row drawn");
        Assert.AreEqual(1, viewModel.Completions.Count, "and the only one a typed number can accept");

        viewModel.ShowZeroStock = true;

        Assert.AreEqual(2, viewModel.VisualCompletions.Count, "the box shows the part the system holds none of");
        Assert.AreEqual(2, viewModel.Completions.Count, "and makes it acceptable without asking the plant again");
    }

    /// <summary>
    /// A term whose matches all have no stock is not an unknown number: both systems answered, so the step says why
    /// the list is empty and points at the box instead of telling the requester neither system knows the part.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartViewModelTests_AMatchWithNoStock_IsNotReportedAsAnUnknownNumber()
    {
        var (viewModel, _) = Create(
            completions: (MTM_Waitlist.GenericRequest.Models.GenericRequestPartOption[])
            [
                new("100-BBB", "Bracket", SequenceSource.VisualOwnPart, QuantityOnHand: 0m),
            ]);

        await viewModel.LoadAsync();
        viewModel.NoteTypedTerm("100");
        await viewModel.SearchOnFocusLostAsync();

        Assert.IsFalse(viewModel.HasNoMatch, "both systems answered, so the number is not unknown");
        Assert.IsTrue(viewModel.HasNoStockMatch, "the step says every match has no stock instead");
        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Visible,
            viewModel.NoStockMatchVisibility,
            "and the line is drawn where the requester is looking");
        Assert.AreEqual(0, viewModel.Completions.Count, "nothing is offered to collect");
    }

    /// <summary>
    /// A part row. Its kind is the plant's classification of it, so a row that should read as a coil or a flatstock
    /// carries the commodity code the plant gives one — never a number prefix, which the plant's own master
    /// contradicts (<c>MMC</c> holds flatstock parts and <c>MMF</c> holds coils).
    /// </summary>
    private static GenericRequestPartOption Part(string partNumber, string commodityCode = "", string productCode = "RM_PRESS") =>
        new(partNumber, string.Empty, SequenceSource.VisualOwnPart, productCode, commodityCode, QuantityOnHand: 5m);

    /// <summary>A row the plant classifies as coil stock.</summary>
    private static GenericRequestPartOption Coil(string partNumber) => Part(partNumber, "M Matl Coil");

    /// <summary>A row the plant classifies as flatstock.</summary>
    private static GenericRequestPartOption Flatstock(string partNumber) => Part(partNumber, "M Matl Flat");

    /// <summary>A row the plant classifies as a stamped production part.</summary>
    private static GenericRequestPartOption StampedPart(string partNumber) => Part(partNumber, "E Stamped Item");

    private static (GenericRequestPartViewModel ViewModel, StubGenericRequestNavigator Navigator) Create(
        IReadOnlyList<GenericRequestPartOption> completions,
        GenericRequestQuantityReading? reading = null,
        GenericRequestQuantityReading? partWideReading = null,
        GenericRequestStepResult<GenericRequestPartOption>? answer = null)
    {
        var data = new StubPartData
        {
            Completions = answer ?? (completions.Count == 0
                ? GenericRequestStepResult<GenericRequestPartOption>.Empty(DateTimeOffset.UtcNow)
                : GenericRequestStepResult<GenericRequestPartOption>.Populated(completions, DateTimeOffset.UtcNow)),
            Reading = reading ?? GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow),
            PartWideReading = partWideReading ?? GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow),
        };

        var navigator = new StubGenericRequestNavigator();
        return (new GenericRequestPartViewModel(data, navigator, new StubPartClassificationProvider()), navigator);
    }

    /// <summary>The part step's two answers, held in memory so a test can say what the plant would say.</summary>
    private sealed class StubPartData : IGenericRequestPartData
    {
        public GenericRequestStepResult<GenericRequestPartOption> Completions { get; init; } =
            GenericRequestStepResult<GenericRequestPartOption>.Empty(DateTimeOffset.UtcNow);

        /// <summary>
        /// Answers a completion read term by term, so a test can hold one read open while the next one lands.
        /// When null, every read answers <see cref="Completions"/>.
        /// </summary>
        public Func<string, Task<GenericRequestStepResult<GenericRequestPartOption>>>? CompletionsFactory { get; init; }

        public GenericRequestQuantityReading Reading { get; init; } =
            GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow);

        /// <summary>
        /// The answer a part card's or a coil's part-wide quantity read gets, which is the question asked whenever the
        /// stated card names no operation.
        /// </summary>
        public GenericRequestQuantityReading PartWideReading { get; init; } =
            GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow);

        /// <summary>The part numbers a part-wide read was made for, so a test can prove the sequence path was not used.</summary>
        public List<string> PartWideReads { get; } = new();

        public Task<GenericRequestPartCompletions> ReadCompletionsAsync(
            string term,
            CancellationToken cancellationToken = default) =>
            CompletionsFactory is { } factory
                ? Answer(factory(term))
                : Task.FromResult(GenericRequestPartCompletionsTest.From(Completions));

        private static async Task<GenericRequestPartCompletions> Answer(
            Task<GenericRequestStepResult<GenericRequestPartOption>> answer) =>
            GenericRequestPartCompletionsTest.From(await answer.ConfigureAwait(false));

        public Task<GenericRequestQuantityReading> ReadQuantityAsync(
            string partNumber,
            string sequence,
            CancellationToken cancellationToken = default) => Task.FromResult(Reading);

        public Task<GenericRequestQuantityReading> ReadPartQuantityAsync(
            string partNumber,
            CancellationToken cancellationToken = default)
        {
            PartWideReads.Add(partNumber);
            return Task.FromResult(PartWideReading);
        }
    }
}
