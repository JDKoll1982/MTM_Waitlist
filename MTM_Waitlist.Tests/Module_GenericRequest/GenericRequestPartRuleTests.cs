using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.ViewModels;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// Locks the part step's accept-or-refuse decision where it now lives: the view model, not the page's code-behind.
/// Every input the page used to accept is still accepted and every input it used to refuse is still refused, so the
/// move changed where the rule is and nothing about what it does (026 FR-012, FR-013).
/// </summary>
[TestClass]
public sealed class GenericRequestPartRuleTests
{
    private static readonly GenericRequestPartOption[] s_completions =
    [
        new("100-AAA", "Bracket", SequenceSource.VisualOwnPart),
        new("100-AAA-01", "Bracket, revised", SequenceSource.WipFloor),
    ];

    [TestMethod]
    public async Task ViewModel_GenericRequestPartRuleTests_SubmitQuery_ATypedNumberTheCompletionsNameExactlyIsAccepted()
    {
        var (viewModel, navigator) = Create(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            s_completions,
            DateTimeOffset.UtcNow));

        viewModel.SearchText = "100";
        await viewModel.SearchAsync();

        await viewModel.SubmitQueryAsync(chosen: null, typedNumber: "  100-aaa  ");

        Assert.IsFalse(viewModel.HasNoMatch, "a number a source named is not a refusal");
        Assert.AreEqual("100-AAA", viewModel.AcceptedPart?.PartNumber);
        Assert.AreEqual("100-AAA", navigator.Draft.PartNumber);
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestPartRuleTests_SubmitQuery_ATypedNumberThatOnlyAppearsInsideALongerPartNumberIsRefused()
    {
        var (viewModel, navigator) = Create(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            s_completions,
            DateTimeOffset.UtcNow));

        viewModel.SearchText = "100";
        await viewModel.SearchAsync();

        await viewModel.SubmitQueryAsync(chosen: null, typedNumber: "100-AAA-0");

        Assert.IsTrue(viewModel.HasNoMatch, "a number only a longer part number contains is refused rather than guessed at");
        Assert.IsNull(viewModel.AcceptedPart);
        Assert.AreEqual(0, viewModel.Completions.Count);
        Assert.AreEqual(string.Empty, navigator.Draft.PartNumber);
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestPartRuleTests_SubmitQuery_ATypedNumberNoCompletionNamesIsRefused()
    {
        var (viewModel, navigator) = Create(GenericRequestStepResult<GenericRequestPartOption>.Empty(DateTimeOffset.UtcNow));

        viewModel.SearchText = "ZZZ-NOT-A-PART";
        await viewModel.SearchAsync();

        await viewModel.SubmitQueryAsync(chosen: null, typedNumber: "ZZZ-NOT-A-PART");

        Assert.IsTrue(viewModel.HasNoMatch);
        Assert.IsNull(viewModel.AcceptedPart);
        Assert.AreEqual(string.Empty, navigator.Draft.PartNumber);
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestPartRuleTests_SubmitQuery_AFailedCompletionReadRefusesNothing()
    {
        var (viewModel, navigator) = Create(GenericRequestStepResult<GenericRequestPartOption>.Unavailable(DateTimeOffset.UtcNow));

        viewModel.SearchText = "100-AAA";
        await viewModel.SearchAsync();

        await viewModel.SubmitQueryAsync(chosen: null, typedNumber: "100-AAA");

        Assert.AreEqual(GenericRequestPresentation.Unavailable, viewModel.Presentation, "the step still shows the attempt");
        Assert.IsFalse(
            viewModel.HasNoMatch,
            "refusing a number nobody was asked about would blame the requester for the plant system being down");
        Assert.IsNull(viewModel.AcceptedPart);
        Assert.AreEqual(string.Empty, navigator.Draft.PartNumber);
    }

    [TestMethod]
    public async Task ViewModel_GenericRequestPartRuleTests_SubmitQuery_APickedSuggestionIsAcceptedWhateverTheBoxHolds()
    {
        var (viewModel, navigator) = Create(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            s_completions,
            DateTimeOffset.UtcNow));

        viewModel.SearchText = "100";
        await viewModel.SearchAsync();

        await viewModel.SubmitQueryAsync(s_completions[1], typedNumber: "100");

        Assert.AreEqual("100-AAA-01", viewModel.AcceptedPart?.PartNumber, "picking a suggestion accepts that suggestion");
        Assert.AreEqual("100-AAA-01", navigator.Draft.PartNumber);
    }

    /// <summary>
    /// A product part is the one kind whose state the number cannot carry, so the four product pickups are chosen from
    /// what the part is and what the requester said about where it is — the cards those pickups used to be are gone.
    /// </summary>
    [TestMethod]
    public void Unit_GenericRequestPartRuleTests_AProductPart_BecomesTheProductPickupForItsStatedState()
    {
        Assert.AreEqual(
            "pickup-fg",
            GenericRequestPartKind.ItemCodeFor("Pickup", RequestPartType.StampedPart, GenericRequestProductState.Finished));
        Assert.AreEqual(
            "pickup-wip",
            GenericRequestPartKind.ItemCodeFor("Pickup", RequestPartType.StampedPart, GenericRequestProductState.InProcess));
        Assert.AreEqual(
            "pickup-outside-service",
            GenericRequestPartKind.ItemCodeFor("Pickup", RequestPartType.StampedPart, GenericRequestProductState.OutsideService));
        Assert.AreEqual(
            "pickup-fg",
            GenericRequestPartKind.ItemCodeFor("Pickup", RequestPartType.StampedPart),
            "a product with no state stated is a finished good, which is what the old card assumed");
    }

    /// <summary>Non-conforming stock outranks the state, because quarantined stock is never a finished good.</summary>
    [TestMethod]
    public void Unit_GenericRequestPartRuleTests_ANonConformingPickup_BecomesTheNcmItem()
    {
        Assert.AreEqual(
            "pickup-ncm",
            GenericRequestPartKind.ItemCodeFor(
                "Pickup",
                RequestPartType.StampedPart,
                GenericRequestProductState.InProcess,
                isNonConforming: true));
    }

    /// <summary>A delivery has no non-conforming row of its own, so the statement leaves its item alone.</summary>
    [TestMethod]
    public void Unit_GenericRequestPartRuleTests_ANonConformingDelivery_KeepsItsDeliverItem()
    {
        Assert.AreEqual(
            "deliver-component",
            GenericRequestPartKind.ItemCodeFor(
                "Deliver",
                RequestPartType.StampedPart,
                GenericRequestProductState.Finished,
                isNonConforming: true));
    }

    /// <summary>
    /// The box's own report is what drives the read: typing reaches the search without the box having to lose focus
    /// first, which is what used to leave the screen showing nothing however much was typed.
    /// </summary>
    [TestMethod]
    public async Task ViewModel_GenericRequestPartRuleTests_TypingReachesTheSearchWithoutLeavingTheBox()
    {
        var (viewModel, _) = Create(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            s_completions,
            DateTimeOffset.UtcNow));

        await viewModel.RestartSearchAsync(isUserInput: true, text: "1");

        Assert.AreEqual("1", viewModel.SearchText, "the typed term is the term the step holds");
        Assert.AreEqual(2, viewModel.Completions.Count, "and the matches for it are drawn as cards");
    }

    /// <summary>
    /// A delivery names where the part goes and not where it stands, so its part is accepted with no sequence to
    /// choose and no quantity to read.
    /// </summary>
    [TestMethod]
    public async Task ViewModel_GenericRequestPartRuleTests_ADeliveryAcceptsThePartWithoutASequence()
    {
        var (viewModel, navigator) = Create(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            s_completions,
            DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Deliver";

        await viewModel.LoadAsync();
        await viewModel.SelectPartFromItemAsync(s_completions[0]);

        Assert.IsFalse(viewModel.NeedsSequence, "a delivery asks for no sequence");
        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Collapsed,
            viewModel.SequenceSectionVisibility,
            "and the sequence list is not drawn at all");
        Assert.IsTrue(viewModel.ContinueCommand.CanExecute(null), "the part alone is the step's answer");
    }

    /// <summary>
    /// A search that answers and matches nothing says so as it settles, rather than leaving the space under the box
    /// blank — which is what made the step look as though it had not searched at all.
    /// </summary>
    [TestMethod]
    public async Task ViewModel_GenericRequestPartRuleTests_ASearchThatMatchesNothing_SaysSoWithoutWaitingForASubmit()
    {
        var (viewModel, _) = Create(GenericRequestStepResult<GenericRequestPartOption>.Empty(DateTimeOffset.UtcNow));

        await viewModel.LoadAsync();
        await viewModel.RestartSearchAsync(isUserInput: true, text: "21-2884");

        Assert.IsTrue(viewModel.HasNoMatch, "the step says the term matched nothing");
        Assert.IsFalse(viewModel.HasCount, "and draws no match count");
        Assert.AreEqual(0, viewModel.Completions.Count);
    }

    /// <summary>A search that matched parts counts them above the cards, as the die step counts its dies.</summary>
    [TestMethod]
    public async Task ViewModel_GenericRequestPartRuleTests_ASearchThatMatches_CountsThePartsAboveTheCards()
    {
        var (viewModel, _) = Create(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            s_completions,
            DateTimeOffset.UtcNow));

        await viewModel.LoadAsync();
        await viewModel.RestartSearchAsync(isUserInput: true, text: "100");

        Assert.IsFalse(viewModel.HasNoMatch);
        Assert.IsTrue(viewModel.HasCount, "a term that matched draws its count");
        Assert.AreEqual(2, viewModel.Completions.Count);
    }

    /// <summary>
    /// Nothing about a sequence or a quantity is drawn until a part is stated: an empty heading over empty space is
    /// what a screen looks like when it has nothing to say.
    /// </summary>
    [TestMethod]
    public async Task ViewModel_GenericRequestPartRuleTests_NothingIsDrawnBeneathTheBoxUntilAPartIsStated()
    {
        var (viewModel, navigator) = Create(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            s_completions,
            DateTimeOffset.UtcNow));
        navigator.Draft.Category = "Pickup";

        await viewModel.LoadAsync();

        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Collapsed,
            viewModel.SequenceSectionVisibility,
            "the sequence heading waits for a stated part");
        Assert.AreEqual(
            Microsoft.UI.Xaml.Visibility.Collapsed,
            viewModel.QuantityHeadingVisibility,
            "and so does the on-hand heading");
    }

    private static (GenericRequestPartViewModel ViewModel, StubGenericRequestNavigator Navigator) Create(
        GenericRequestStepResult<GenericRequestPartOption> completions)
    {
        var navigator = new StubGenericRequestNavigator();
        return (new GenericRequestPartViewModel(new StubPartData(completions), navigator, new StubPartClassificationProvider()), navigator);
    }

    /// <summary>Only the completion read matters to this rule; the other three answer as an unreachable plant would.</summary>
    private sealed class StubPartData(GenericRequestStepResult<GenericRequestPartOption> completions)
        : IGenericRequestPartData
    {
        public Task<GenericRequestStepResult<GenericRequestPartOption>> ReadCompletionsAsync(
            string term,
            GenericRequestPartSystem system,
            CancellationToken cancellationToken = default) => Task.FromResult(completions);

        public Task<GenericRequestStepResult<GenericRequestSequenceOption>> ReadSequencesAsync(
            string partNumber,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(GenericRequestStepResult<GenericRequestSequenceOption>.Unavailable(DateTimeOffset.UtcNow));

        public Task<GenericRequestQuantityReading> ReadQuantityAsync(
            string partNumber,
            string sequence,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow));

        public Task<GenericRequestQuantityReading> ReadPartQuantityAsync(
            string partNumber,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow));
    }
}
