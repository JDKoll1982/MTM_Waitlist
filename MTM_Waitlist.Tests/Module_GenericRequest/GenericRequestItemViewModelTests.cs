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
    /// The step's choice is the card the requester clicked, and moving the choice replaces it rather than adding a
    /// second one — the step draws no chosen state, so the choice is carried only by the view model.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_TheChoice_IsTheLastCardClickedAndNothingElse()
    {
        var (viewModel, _) = Create(TextAnswerItem(), ItemThatAsksNothing());
        await viewModel.LoadAsync();

        viewModel.Selected = viewModel.Options[1];

        Assert.AreSame(viewModel.Options[1], viewModel.Selected);

        viewModel.Selected = viewModel.Options[0];

        Assert.AreSame(viewModel.Options[0], viewModel.Selected, "the card moved to is the choice");
        Assert.AreNotSame(viewModel.Options[1], viewModel.Selected, "and the card left behind is not");
    }

    /// <summary>A click on a card that asks nothing chooses it and leaves, in one gesture.</summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AClickOnACardThatAsksNothing_ChoosesItAndAdvancesTheStep()
    {
        var (viewModel, navigator) = Create(ItemThatAsksNothing());
        await viewModel.LoadAsync();

        viewModel.SelectFromItem(viewModel.Options[0]);

        Assert.AreEqual(viewModel.Options[0], viewModel.Selected, "the clicked card is the choice");
        Assert.AreEqual(1, navigator.Visited.Count, "the step moves on once, on the click");
        Assert.AreEqual(
            GenericRequestFlowRules.NextStep(navigator.Draft, GenericRequestStep.Item),
            navigator.CurrentStep,
            "the click takes the same step Continue would");
    }

    /// <summary>A click on a card that asks a question chooses it and stays, so the question can be answered.</summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AClickOnACardThatAsksAQuestion_ChoosesItAndWaitsForTheAnswer()
    {
        var (viewModel, navigator) = Create(TextAnswerItem(minLength: 10));
        await viewModel.LoadAsync();

        viewModel.SelectFromItem(viewModel.Options[0]);

        Assert.AreEqual(viewModel.Options[0], viewModel.Selected, "the card is chosen");
        Assert.IsTrue(viewModel.QuestionVisibility == Microsoft.UI.Xaml.Visibility.Visible, "its question is shown");
        Assert.AreEqual(0, navigator.Visited.Count, "nothing is left with: a question left unanswered keeps the step");
    }

    /// <summary>
    /// Once the answer is given, the same click that chooses the card leaves — and a click on a card that is not the
    /// chosen one switches to it rather than acting on the card left behind.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AClickOnAnotherCard_SwitchesTheChoiceRatherThanLeavingOnTheOldOne()
    {
        var (viewModel, navigator) = Create(TextAnswerItem(), ItemThatAsksNothing());
        await viewModel.LoadAsync();
        viewModel.Selected = viewModel.Options[0];
        viewModel.Answer = "a qualified answer";

        viewModel.SelectFromItem(viewModel.Options[1]);

        Assert.AreEqual(viewModel.Options[1], viewModel.Selected, "the card that was clicked is the choice now");
        Assert.AreEqual(1, navigator.Visited.Count, "the step leaves on that click, with the new choice");
    }

    /// <summary>
    /// The step's Continue button belongs to the question, not to the cards: a card is a click away from leaving, so
    /// the button is drawn only once a chosen card has asked something that has to be answered first.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_TheContinueButton_AppearsOnlyBesideAQuestion()
    {
        var (viewModel, _) = Create(ItemThatAsksNothing(), TextAnswerItem());
        await viewModel.LoadAsync();

        Assert.IsFalse(viewModel.ShowsContinue, "the cards alone are the way on, so nothing else is offered");

        viewModel.SelectFromItem(viewModel.Options[1]);

        Assert.IsTrue(viewModel.ShowsContinue, "the card asked a question and cannot be left without an answer");

        viewModel.SelectFromItem(viewModel.Options[0]);

        Assert.IsFalse(viewModel.ShowsContinue, "the card that asks nothing is left on its click, so the button goes");
    }

    /// <summary>A click payload that is not a card changes nothing and does not move the step.</summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AClickThatIsNotACard_ChoosesNothingAndStaysPut()
    {
        var (viewModel, navigator) = Create(ItemThatAsksNothing());
        await viewModel.LoadAsync();
        var stepBefore = navigator.CurrentStep;

        viewModel.SelectFromItem("pickup-die");

        Assert.IsNull(viewModel.Selected, "a payload that is not a card is not a choice");
        Assert.AreEqual(stepBefore, navigator.CurrentStep);
    }

    /// <summary>
    /// A card with no subtitle and no badge draws no block beneath its title, which is what lets its icon and name
    /// centre in the card rather than sit under empty rows.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_ACardWithNoSubtitleOrBadge_PrintsNothingBeneathItsName()
    {
        var (viewModel, _) = Create(ItemThatAsksNothing(), MaterialItem("pickup-coil", "Coil or flatstock"));
        await viewModel.LoadAsync();

        Assert.IsFalse(
            viewModel.Options.Single(option => !option.IsGroup).HasCardMetadata,
            "an item that names itself draws no second block");
        Assert.IsTrue(
            viewModel.Options.First(option => option.IsInventoriedGoodsGroup).HasCardMetadata,
            "an inventoried-goods card carries its system beneath the name");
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
