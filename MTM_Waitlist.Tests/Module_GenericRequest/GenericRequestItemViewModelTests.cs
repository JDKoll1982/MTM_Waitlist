using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.Services;
using MTM_Waitlist.GenericRequest.ViewModels;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The item step offers one card per question — five on Pickup — and carries the one answer a card asks: the
/// description the <c>Other</c> card keeps from its configured question. Every other card's question is asked by the
/// page behind it, so the card itself asks nothing.
/// </summary>
[TestClass]
public sealed class GenericRequestItemViewModelTests
{
    private const string AskedText = "What are you bringing?";

    private const string PartCard = "Part";

    private const string OtherCard = "Other";

    /// <summary>The configured <c>other</c> row: the one card that keeps a configured question of its own.</summary>
    private static GenericRequestItemOption OtherItem(int minLength = 5) => new(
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

    private static (GenericRequestItemViewModel ViewModel, StubGenericRequestNavigator Navigator) Create(
        params GenericRequestItemOption[] configuredItems)
    {
        var data = new StubGenericRequestStepData
        {
            Items = configuredItems.Length == 0
                ? GenericRequestStepResult<GenericRequestItemOption>.Unavailable(DateTimeOffset.UtcNow)
                : GenericRequestStepResult<GenericRequestItemOption>.Populated(configuredItems, DateTimeOffset.UtcNow),
        };
        var navigator = new StubGenericRequestNavigator();
        navigator.Draft.Category = RequestCategory.Pickup.ToString();

        return (new GenericRequestItemViewModel(data, navigator), navigator);
    }

    private static GenericRequestItemOption Card(GenericRequestItemViewModel viewModel, string title) =>
        viewModel.Options.Single(option => option.Name == title);

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AnAnswerShorterThanTheQuestionAllowsWillNotAdvance()
    {
        var (viewModel, navigator) = Create(OtherItem(minLength: 10));
        await viewModel.LoadAsync();

        viewModel.Selected = Card(viewModel, OtherCard);

        viewModel.Answer = "short";

        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null), "a too-short answer must not be accepted");

        viewModel.Answer = "a full sentence";

        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "a valid answer must be accepted");

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual("a full sentence", navigator.Draft.Answer, "the answer should be recorded on the draft");
        Assert.AreEqual("other", navigator.Draft.ItemCode, "the description's stored item code should be recorded");
        Assert.AreEqual(15, navigator.Draft.EstimatedMinutes, "the configured allotment should be recorded");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_ACardThatAsksNothingAdvancesWithoutAnAnswer()
    {
        var (viewModel, navigator) = Create(OtherItem());
        await viewModel.LoadAsync();

        viewModel.Selected = Card(viewModel, PartCard);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(
            string.Empty,
            navigator.Draft.Answer,
            "a card whose question the page behind it asks records no answer here");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AClearedAnswerIsReadAsNoAnswerRatherThanCrashing()
    {
        var (viewModel, _) = Create(OtherItem());
        await viewModel.LoadAsync();

        viewModel.Selected = Card(viewModel, OtherCard);

        // The option list reports a null selected item whenever its contents change, and the free-text box shares the
        // same answer, so a null reaches this property while the requester is typing (owner report, 2026-12-11).
        viewModel.Answer = null!;

        Assert.AreEqual(
            string.Empty,
            viewModel.Answer,
            "a cleared answer is no answer, not a null string the length check would trip over");
        Assert.IsTrue(viewModel.IsAnswerIncomplete, "and the step says the answer is still owed");
        Assert.IsFalse(viewModel.ContinueCommand.CanExecute(null), "so the flow does not advance on nothing");

        viewModel.Answer = "the standing desk by the window";

        Assert.IsFalse(viewModel.IsAnswerIncomplete, "a real answer completes the question");
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "and the flow may advance");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_TheOptionListClearingItselfDoesNotDeleteATypedAnswer()
    {
        // The symptom this pins: the free-text box and the option list were bound to one answer, so the empty list a
        // text question draws reported a null selection on every keystroke and wrote it back over what was typed
        // (owner report, 2026-12-11).
        var (viewModel, _) = Create(OtherItem());
        await viewModel.LoadAsync();

        viewModel.Selected = Card(viewModel, OtherCard);
        viewModel.Answer = "the standing desk";

        viewModel.SelectedOption = null;

        Assert.AreEqual(
            "the standing desk",
            viewModel.Answer,
            "the list reporting that it has nothing chosen says nothing about what was typed in the box");
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "so the typed answer still carries the step");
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
    public async Task Unit_GenericRequestItemViewModelTests_ChoosingADifferentCardClearsThePreviousAnswer()
    {
        var (viewModel, _) = Create(OtherItem());
        await viewModel.LoadAsync();

        viewModel.Selected = Card(viewModel, OtherCard);
        viewModel.Answer = "bring the cracked riser table";
        viewModel.Selected = Card(viewModel, PartCard);

        Assert.AreEqual(
            string.Empty,
            viewModel.Answer,
            "an answer given for one card is not an answer to another card's question");
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_ThePartCard_RecordsTheSystemAndNamesNoMaterial()
    {
        var (viewModel, navigator) = Create(OtherItem());

        await viewModel.LoadAsync();

        viewModel.Selected = Card(viewModel, PartCard);
        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(
            GenericRequestPartSystem.Visual,
            navigator.Draft.PartSystem,
            "the part card says which system the number is looked up in first");
        Assert.IsTrue(navigator.Draft.RequiresPart, "the part number is stated on the next step");
        Assert.AreEqual(
            string.Empty,
            navigator.Draft.ItemCode,
            "the card writes no code of its own: the number decides which material item the request becomes");
        Assert.AreEqual(PartCard, navigator.Draft.ItemName);
    }

    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_ThePartCard_KeepsTheSystemTheDraftRecorded()
    {
        var (viewModel, navigator) = Create(OtherItem());
        navigator.Draft.PartSystem = GenericRequestPartSystem.Wip;
        navigator.Draft.ItemCode = "pickup-coil";
        navigator.Draft.ItemName = "Coil or flatstock";
        navigator.Draft.PartNumber = "MMC0000658";
        navigator.Draft.PartType = RequestPartType.Coil;
        navigator.Draft.Sequence = "10";

        await viewModel.LoadAsync();

        Assert.IsNotNull(viewModel.Selected, "the draft's item code reads as the card that produces it");
        Assert.AreEqual(PartCard, viewModel.Selected.Name);

        await viewModel.ContinueCommand.ExecuteAsync(null);

        Assert.AreEqual(
            GenericRequestPartSystem.Wip,
            navigator.Draft.PartSystem,
            "re-picking the same card must not move a proved part to the other system");
        Assert.AreEqual("MMC0000658", navigator.Draft.PartNumber, "and must not forget the part that was proved");
    }

    /// <summary>
    /// The step's choice is the card the requester clicked, and moving the choice replaces it rather than adding a
    /// second one — the step draws no chosen state, so the choice is carried only by the view model.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_TheChoice_IsTheLastCardClickedAndNothingElse()
    {
        var (viewModel, _) = Create(OtherItem());
        await viewModel.LoadAsync();
        var part = Card(viewModel, PartCard);
        var other = Card(viewModel, OtherCard);

        viewModel.Selected = part;

        Assert.AreSame(part, viewModel.Selected);

        viewModel.Selected = other;

        Assert.AreSame(other, viewModel.Selected, "the card moved to is the choice");
        Assert.AreNotSame(part, viewModel.Selected, "and the card left behind is not");
    }

    /// <summary>A click on a card that asks nothing chooses it and leaves, in one gesture.</summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AClickOnACardThatAsksNothing_ChoosesItAndAdvancesTheStep()
    {
        var (viewModel, navigator) = Create(OtherItem());
        await viewModel.LoadAsync();
        var part = Card(viewModel, PartCard);

        viewModel.SelectFromItem(part);

        Assert.AreEqual(part, viewModel.Selected, "the clicked card is the choice");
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
        var (viewModel, navigator) = Create(OtherItem(minLength: 10));
        await viewModel.LoadAsync();
        var other = Card(viewModel, OtherCard);

        viewModel.SelectFromItem(other);

        Assert.AreEqual(other, viewModel.Selected, "the card is chosen");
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
        var (viewModel, navigator) = Create(OtherItem());
        await viewModel.LoadAsync();
        viewModel.Selected = Card(viewModel, OtherCard);
        viewModel.Answer = "a qualified answer";

        viewModel.SelectFromItem(Card(viewModel, PartCard));

        Assert.AreEqual(PartCard, viewModel.Selected.Name, "the card that was clicked is the choice now");
        Assert.AreEqual(1, navigator.Visited.Count, "the step leaves on that click, with the new choice");
    }

    /// <summary>
    /// The step's Continue button belongs to the question, not to the cards: a card is a click away from leaving, so
    /// the button is drawn only once a chosen card has asked something that has to be answered first.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_TheContinueButton_AppearsOnlyBesideAQuestion()
    {
        var (viewModel, _) = Create(OtherItem());
        await viewModel.LoadAsync();

        viewModel.Selected = Card(viewModel, PartCard);

        Assert.IsFalse(viewModel.ShowsContinue, "the cards alone are the way on, so nothing else is offered");

        viewModel.Selected = Card(viewModel, OtherCard);

        Assert.IsTrue(viewModel.ShowsContinue, "the card asked a question and cannot be left without an answer");
    }

    /// <summary>A click payload that is not a card changes nothing and does not move the step.</summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_AClickThatIsNotACard_ChoosesNothingAndStaysPut()
    {
        var (viewModel, navigator) = Create(OtherItem());
        await viewModel.LoadAsync();
        var stepBefore = navigator.CurrentStep;

        viewModel.SelectFromItem("pickup-die");

        Assert.IsNull(viewModel.Selected, "a payload that is not a card is not a choice");
        Assert.AreEqual(stepBefore, navigator.CurrentStep);
    }

    /// <summary>
    /// Every card says what it asks, so each one draws its caption beneath its title rather than centring a bare name.
    /// </summary>
    [TestMethod]
    public async Task Unit_GenericRequestItemViewModelTests_EveryCard_PrintsItsCaptionBeneathItsName()
    {
        var (viewModel, _) = Create(OtherItem());
        await viewModel.LoadAsync();

        CollectionAssert.AreEquivalent(
            viewModel.Options.ToArray(),
            viewModel.Options.Where(option => option.HasCardCaption).ToArray(),
            "every card says what it asks");
    }
}
