using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.ViewModels;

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
