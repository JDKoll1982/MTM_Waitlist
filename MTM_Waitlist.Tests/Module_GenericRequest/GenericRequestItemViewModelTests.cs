using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.Services;
using MTM_Waitlist.GenericRequest.ViewModels;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The item step records the answer its item's own configuration asks for, refuses to move on without one, and reports
/// an answer source it cannot read instead of offering a substitute (016-generic-wc-request-foundation, FR-006,
/// FR-007, FR-012, FR-021).
/// </summary>
[TestClass]
public sealed class GenericRequestItemViewModelTests
{
    private const string AskedText = "What are you bringing?";

    private static GenericRequestItemOption TextAnswerItem(int minLength = 5) => new(
        Code: "other",
        Name: "Other",
        NeedsPart: false,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: false,
        PromptText: AskedText,
        AnswerKind: GenericRequestAnswerKind.Text,
        AnswerOptions: Array.Empty<string>(),
        MinLength: minLength,
        MaxLength: 200,
        AllottedMinutes: 15);

    private static GenericRequestItemOption FinishedProductPickup(string code) => new(
        Code: code,
        Name: "Finished Product",
        NeedsPart: false,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: false,
        PromptText: string.Empty,
        AnswerKind: GenericRequestAnswerKind.None,
        AnswerOptions: Array.Empty<string>(),
        MinLength: 0,
        MaxLength: 0,
        AllottedMinutes: null);

    private static GenericRequestItemOption ItemThatAsksNothing() => new(
        Code: "pickup-riser-table",
        Name: "Riser Table",
        NeedsPart: false,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: false,
        PromptText: string.Empty,
        AnswerKind: GenericRequestAnswerKind.None,
        AnswerOptions: Array.Empty<string>(),
        MinLength: 0,
        MaxLength: 0,
        AllottedMinutes: null);

    private static (GenericRequestItemViewModel ViewModel, StubGenericRequestNavigator Navigator) Create(
        params GenericRequestItemOption[] options)
    {
        var data = new StubGenericRequestStepData
        {
            Items = options.Length == 0
                ? GenericRequestStepResult<GenericRequestItemOption>.Unavailable(DateTimeOffset.UtcNow)
                : GenericRequestStepResult<GenericRequestItemOption>.Populated(options, DateTimeOffset.UtcNow),
        };
        var navigator = new StubGenericRequestNavigator();

        return (new GenericRequestItemViewModel(data, navigator), navigator);
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AnAnswerShorterThanTheQuestionAllowsWillNotAdvance()
    {
        var (viewModel, navigator) = Create(TextAnswerItem(minLength: 10));
        await viewModel.LoadAsync();
        viewModel.Selected = viewModel.Options[0];

        viewModel.Answer = "short";

        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null), "a too-short answer must not be accepted");

        viewModel.Answer = "a full sentence";

        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "a valid answer must be accepted");

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual("a full sentence", navigator.Draft.Answer, "the answer should be recorded on the draft");
        Assert.AreEqual("other", navigator.Draft.ItemCode, "the item's catalogue code should be recorded, not its label");
        Assert.AreEqual(15, navigator.Draft.EstimatedMinutes, "the item's configured allotment should be recorded");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AnItemThatAsksNothingAdvancesWithoutAnAnswer()
    {
        var (viewModel, navigator) = Create(ItemThatAsksNothing());
        await viewModel.LoadAsync();
        viewModel.Selected = viewModel.Options[0];

        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "an item that asks nothing needs no answer");

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(string.Empty, navigator.Draft.Answer);
        Assert.IsNull(navigator.Draft.EstimatedMinutes, "an item that configures no time must record none, not a default");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AnUnreadableItemConfigurationReportsTheSourceUnavailable()
    {
        var (viewModel, _) = Create();

        await viewModel.LoadAsync();

        Assert.AreEqual(
            GenericRequestPresentation.Unavailable,
            viewModel.Presentation,
            "an item whose configuration cannot be read must be reported, not offered without its question");
        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null), "the step must not advance past an unreadable source");
    }

    /// <summary>
    /// The four finished-product pickups are one card: a person collecting the product is not choosing between
    /// finished goods, non-conforming stock, work in process and outside service by name, so the set is folded into a
    /// single card that opens the page asking which kind it is.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_FinishedProductPickups_AreOfferedAsOneCardPerSystem()
    {
        var (viewModel, _) = Create(
            FinishedProductPickup("pickup-fg"),
            FinishedProductPickup("pickup-ncm"),
            FinishedProductPickup("pickup-wip"),
            FinishedProductPickup("pickup-outside-service"),
            ItemThatAsksNothing());

        await viewModel.LoadAsync();

        Assert.AreEqual(3, viewModel.Options.Count, "the four finished-product pickups answer as one card per plant system");
        Assert.IsTrue(viewModel.Options[0].IsFinishedProductGroup);
        Assert.AreEqual(GenericRequestPartSystem.Visual, viewModel.Options[0].PartSystem);
        Assert.IsTrue(viewModel.Options[1].IsFinishedProductGroup);
        Assert.AreEqual(GenericRequestPartSystem.Wip, viewModel.Options[1].PartSystem);
        Assert.AreEqual(
            RequestItemCatalog.ResolveFinishedProductPickupLabel(),
            viewModel.Options[0].Name,
            "both cards carry the label the product pickups already share");
        Assert.AreEqual(
            "VISUAL",
            viewModel.Options[0].CardDetail,
            "the card says which system the product's part number is looked up in");
        Assert.AreEqual("WIP App", viewModel.Options[1].CardDetail);
        Assert.IsFalse(viewModel.Options[2].IsFinishedProductGroup);
        Assert.AreEqual("pickup-riser-table", viewModel.Options[2].Code, "every other item keeps its own card");
    }

    /// <summary>
    /// The card names no item, so it cannot leave the step until the page behind it has named the kind — and when
    /// the draft already names one, the card reads as the chosen one and leaving keeps that item.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_TheFinishedProductCard_NamesNoItemOfItsOwn()
    {
        var (viewModel, navigator) = Create(
            FinishedProductPickup("pickup-fg"),
            FinishedProductPickup("pickup-wip"));
        await viewModel.LoadAsync();

        viewModel.Selected = viewModel.Options[0];

        Assert.IsFalse(
            viewModel.ContinueCommand.CanExecute(null),
            "the card has not named a kind yet, so the step cannot carry an item");

        navigator.Draft.ItemCode = "pickup-wip";
        await viewModel.LoadAsync();

        Assert.IsNotNull(viewModel.Selected);
        Assert.IsTrue(
            viewModel.Selected.IsFinishedProductGroup,
            "a draft that already names a finished-product pickup reads as the one card");
        Assert.IsTrue(
            viewModel.Options.Contains(viewModel.Selected),
            "the chosen card is one of the cards the grid draws");
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null));

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual("pickup-wip", navigator.Draft.ItemCode, "the kind the page recorded is the item that is kept");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_TheFinishedProductCard_OpensThePageThatAsksTheKind()
    {
        var (viewModel, navigator) = Create(FinishedProductPickup("pickup-fg"));
        await viewModel.LoadAsync();

        viewModel.OpenFinishedProductChooserCommand.Execute(null);

        Assert.AreEqual(1, navigator.FinishedProductChooserCount);
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_ChoosingADifferentItemClearsThePreviousAnswer()
    {
        var second = TextAnswerItem() with { Code = "pickup-hopper", Name = "Hopper" };
        var (viewModel, _) = Create(TextAnswerItem(), second);
        await viewModel.LoadAsync();

        viewModel.Selected = viewModel.Options[0];
        viewModel.Answer = "bring the cracked riser table";
        viewModel.Selected = viewModel.Options[1];

        Assert.AreEqual(
            string.Empty,
            viewModel.Answer,
            "an answer given for one item is not an answer to another item's question");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_TheMaterialItemsAreOfferedAsInventoriedGoodsCards()
    {
        // The per-material items are replaced by one card per plant system: the requester knows the number they are
        // collecting, and the number decides which of those items the request becomes.
        var (viewModel, _) = Create(
            MaterialItem("pickup-coil", "Coil or flatstock"),
            MaterialItem("pickup-component", "Component"),
            DieItem());

        await viewModel.LoadAsync();

        Assert.AreEqual(3, viewModel.Options.Count, "two material items and one die answer as two cards and a die");
        Assert.IsTrue(viewModel.Options[0].IsInventoriedGoodsGroup);
        Assert.AreEqual("Inventoried Goods", viewModel.Options[0].Name);
        Assert.AreEqual("Inventoried with:", viewModel.Options[0].CardCaption);
        Assert.AreEqual("VISUAL", viewModel.Options[0].CardDetail);
        Assert.AreEqual(GenericRequestPartSystem.Visual, viewModel.Options[0].PartSystem);
        Assert.IsTrue(viewModel.Options[0].NeedsPart, "the part number is what the card is about");

        Assert.IsTrue(viewModel.Options[1].IsInventoriedGoodsGroup);
        Assert.AreEqual("WIP App", viewModel.Options[1].CardDetail);
        Assert.AreEqual(GenericRequestPartSystem.Wip, viewModel.Options[1].PartSystem);

        Assert.AreEqual("pickup-die", viewModel.Options[2].Code, "the die keeps its own card");
        Assert.IsFalse(viewModel.Options[2].IsGroup, "a die card names the die, so it is not a group");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_TheInventoriedGoodsCard_RecordsTheSystemAndNamesNoItem()
    {
        var (viewModel, navigator) = Create(
            MaterialItem("pickup-coil", "Coil or flatstock"),
            MaterialItem("pickup-component", "Component"));

        await viewModel.LoadAsync();

        viewModel.Selected = viewModel.Options.Single(option => option.PartSystem == GenericRequestPartSystem.Wip);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(
            GenericRequestPartSystem.Wip,
            navigator.Draft.PartSystem,
            "the card says which system the number is looked up in");
        Assert.IsTrue(navigator.Draft.RequiresPart, "the part number is stated on the next step");
        Assert.AreEqual(
            string.Empty,
            navigator.Draft.ItemCode,
            "the card writes no code of its own: the part number decides which item the request becomes");
        Assert.AreEqual("Inventoried Goods", navigator.Draft.ItemName);
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_ChangingTheSystemForgetsAPartLookedUpInTheOther()
    {
        var (viewModel, navigator) = Create(
            MaterialItem("pickup-coil", "Coil or flatstock"),
            MaterialItem("pickup-component", "Component"));
        navigator.Draft.ItemCode = "pickup-coil";
        navigator.Draft.ItemName = "Coil or flatstock";
        navigator.Draft.PartNumber = "MMC0000658";
        navigator.Draft.PartType = RequestPartType.Coil;
        navigator.Draft.Sequence = "10";
        navigator.Draft.PartSystem = GenericRequestPartSystem.Visual;

        await viewModel.LoadAsync();

        Assert.IsNotNull(viewModel.Selected, "the draft's item reads as the card it came from");
        Assert.AreEqual(GenericRequestPartSystem.Visual, viewModel.Selected.PartSystem);

        viewModel.Selected = viewModel.Options.Single(option => option.PartSystem == GenericRequestPartSystem.Wip);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(GenericRequestPartSystem.Wip, navigator.Draft.PartSystem);
        Assert.AreEqual(
            string.Empty,
            navigator.Draft.PartNumber,
            "a number proved in one system is not a number proved in the other");
        Assert.AreEqual(RequestPartType.Unknown, navigator.Draft.PartType);
        Assert.AreEqual(string.Empty, navigator.Draft.Sequence);
    }

    /// <summary>
    /// The cards draw their own outline and check, so the chosen card is the only one marked chosen — including after
    /// the requester moves the choice from one card to another.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_TheChosenCard_IsTheOnlyOneMarkedChosen()
    {
        var (viewModel, _) = Create(TextAnswerItem(), ItemThatAsksNothing());
        await viewModel.LoadAsync();

        viewModel.Selected = viewModel.Options[1];

        Assert.IsFalse(viewModel.Options[0].IsSelected, "a card that was not chosen draws no outline");
        Assert.IsTrue(viewModel.Options[1].IsSelected, "the chosen card draws the outline and the check");

        viewModel.Selected = viewModel.Options[0];

        Assert.IsTrue(viewModel.Options[0].IsSelected, "the card the requester moved to draws the outline");
        Assert.IsFalse(viewModel.Options[1].IsSelected, "and the card left behind stops drawing it");
    }

    /// <summary>A double tap on the chosen card is the shortcut past Continue, and leaves exactly as Continue does.</summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_ADoubleTapOnTheChosenCard_AdvancesTheStep()
    {
        var (viewModel, navigator) = Create(ItemThatAsksNothing());
        await viewModel.LoadAsync();
        viewModel.Selected = viewModel.Options[0];

        viewModel.AdvanceFromDoubleTap(viewModel.Options[0]);

        Assert.AreEqual(1, navigator.Visited.Count, "the step moves on once");
        Assert.AreEqual(
            GenericRequestFlowRules.NextStep(navigator.Draft, GenericRequestStep.Item),
            navigator.CurrentStep,
            "the shortcut takes the same step Continue would");
    }

    /// <summary>A double tap on a card that is not the chosen one chooses nothing: the first tap has not moved yet.</summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_ADoubleTapOnACardThatIsNotChosen_LeavesTheStep()
    {
        var (viewModel, navigator) = Create(TextAnswerItem(), ItemThatAsksNothing());
        await viewModel.LoadAsync();
        viewModel.Selected = viewModel.Options[0];
        viewModel.Answer = "a qualified answer";

        viewModel.AdvanceFromDoubleTap(viewModel.Options[1]);

        Assert.AreEqual(0, navigator.Visited.Count, "only the card already chosen is the shortcut");
    }

    /// <summary>The shortcut is refused wherever Continue is, so an unanswered question still needs its answer.</summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_ADoubleTapOnAChosenCardWithAnIncompleteAnswer_LeavesTheStep()
    {
        var (viewModel, navigator) = Create(TextAnswerItem(minLength: 10));
        await viewModel.LoadAsync();
        viewModel.Selected = viewModel.Options[0];
        viewModel.Answer = "short";

        viewModel.AdvanceFromDoubleTap(viewModel.Options[0]);

        Assert.AreEqual(0, navigator.Visited.Count, "a question left unanswered keeps the requester on the step");
    }

    /// <summary>
    /// A card with no subtitle and no badge draws no block beneath its title, which is what lets its icon and name
    /// centre in the card rather than sit under empty rows.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_ACardWithNoSubtitleOrBadge_PrintsNothingBeneathItsName()
    {
        var (viewModel, _) = Create(ItemThatAsksNothing(), FinishedProductPickup("pickup-fg"));
        await viewModel.LoadAsync();

        Assert.IsFalse(viewModel.Options[0].HasCardMetadata, "an item that names itself and its system draws no second block");
        Assert.IsTrue(viewModel.Options[1].HasCardMetadata, "a finished-product card carries its system beneath the name");
    }

    /// <summary>A catalogue item the inventoried-goods cards stand for.</summary>
    private static GenericRequestItemOption MaterialItem(string code, string name) => new(
        Code: code,
        Name: name,
        NeedsPart: true,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: false,
        PromptText: string.Empty,
        AnswerKind: GenericRequestAnswerKind.None,
        AnswerOptions: Array.Empty<string>(),
        MinLength: 0,
        MaxLength: 0,
        AllottedMinutes: null);

    /// <summary>The die item, which keeps its own card.</summary>
    private static GenericRequestItemOption DieItem() => new(
        Code: "pickup-die",
        Name: "Die",
        NeedsPart: false,
        NeedsDunnage: false,
        NeedsScrap: false,
        NeedsDie: true,
        PromptText: string.Empty,
        AnswerKind: GenericRequestAnswerKind.None,
        AnswerOptions: Array.Empty<string>(),
        MinLength: 0,
        MaxLength: 0,
        AllottedMinutes: null);
}
