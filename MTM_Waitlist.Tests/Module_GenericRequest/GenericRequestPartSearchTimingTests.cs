using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.ViewModels;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The part box searches on every keystroke, as the die box does, and the newest answer is the one that draws
/// (PERF-001).
/// </summary>
/// <remarks>
/// <para>
/// <b>The behaviour this pins.</b> The cards under the box used to change only after typing stopped, so a person
/// narrowing a part number watched a still screen and then a jump. They now follow the term as it is typed: each
/// keystroke asks, the previous read is cancelled, and an answer the plant had already given is discarded by its own
/// generation number rather than being allowed to repaint a newer term.
/// </para>
/// <para>
/// The tests drive exactly what the page drives: <see cref="GenericRequestPartViewModel.RestartSearchAsync"/> for a
/// typed change, with the box's own text.
/// </para>
/// </remarks>
[TestClass]
public sealed class GenericRequestPartSearchTimingTests
{
    [TestMethod]
    public async Task Audit_GenericRequestPartSearchTimingTests_EveryKeystrokeAsksTheReaderAndTheNewestAnswerDraws()
    {
        var data = new RecordingPartData();
        var viewModel = new GenericRequestPartViewModel(
            data,
            new StubGenericRequestNavigator(),
            new StubPartClassificationProvider());

        var typed = string.Empty;
        foreach (var character in "MTC123")
        {
            typed += character;
            await viewModel.RestartSearchAsync(isUserInput: true, text: typed);
        }

        CollectionAssert.AreEqual(
            new[] { "M", "MT", "MTC", "MTC1", "MTC12", "MTC123" },
            data.Asked,
            "each keystroke is its own read, as the die step asks on each keystroke");
        Assert.AreEqual(
            "MTC123",
            viewModel.Completions.Single().PartNumber,
            "the newest term's answer is the one on screen");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartSearchTimingTests_AnAnswerThePlantAlreadyGaveCannotOverwriteTheNewerOne()
    {
        // A read the plant has already answered comes back as an answer, not as a cancellation: the older read is
        // cancelled but its result still arrives, and only its own generation tells the two apart.
        var stalled = new TaskCompletionSource<GenericRequestStepResult<GenericRequestPartOption>>();
        var data = new RecordingPartData();
        data.Stall("MTC12", stalled.Task);

        var viewModel = new GenericRequestPartViewModel(
            data,
            new StubGenericRequestNavigator(),
            new StubPartClassificationProvider());

        var older = viewModel.RestartSearchAsync(isUserInput: true, text: "MTC12");
        await data.WaitForReadAsync();

        await viewModel.RestartSearchAsync(isUserInput: true, text: "MTC1234567");

        Assert.AreEqual(1, viewModel.Completions.Count, "the newer answer drew while the older read was still in flight.");

        stalled.SetResult(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            (GenericRequestPartOption[])[Part("MTC12")],
            DateTimeOffset.UtcNow));
        await older;

        Assert.AreEqual(
            "MTC1234567",
            viewModel.Completions.Single().PartNumber,
            "the superseded answer replaced the newest one instead of being discarded by its own generation");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartSearchTimingTests_ErasingTheTermClearsTheCardsAndAnInFlightAnswerCannotRepaintThem()
    {
        var stalled = new TaskCompletionSource<GenericRequestStepResult<GenericRequestPartOption>>();
        var data = new RecordingPartData();
        data.Stall("MTC12", stalled.Task);

        var viewModel = new GenericRequestPartViewModel(
            data,
            new StubGenericRequestNavigator(),
            new StubPartClassificationProvider());

        var older = viewModel.RestartSearchAsync(isUserInput: true, text: "MTC12");
        await data.WaitForReadAsync();

        await viewModel.RestartSearchAsync(isUserInput: true, text: string.Empty);

        Assert.AreEqual(0, viewModel.Completions.Count, "an erased term has nothing to offer");
        Assert.IsFalse(viewModel.HasNoMatch, "an erased term is not a miss, it is no question");

        stalled.SetResult(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            (GenericRequestPartOption[])[Part("MTC12")],
            DateTimeOffset.UtcNow));
        await older;

        Assert.AreEqual(0, viewModel.Completions.Count, "the erased term's answer cannot put its cards back");
    }

    private static GenericRequestPartOption Part(string partNumber) =>
        new(partNumber, string.Empty, SequenceSource.VisualOwnPart);

    /// <summary>The part seam, recording every term it is asked about and signalling when a read reaches it.</summary>
    private sealed class RecordingPartData : IGenericRequestPartData
    {
        private readonly Dictionary<string, Task<GenericRequestStepResult<GenericRequestPartOption>>> _stalled =
            new(StringComparer.Ordinal);

        private readonly SemaphoreSlim _asked = new(0);

        public List<string> Asked { get; } = new();

        /// <summary>Holds one term's answer open, as a read the plant has answered but not yet returned.</summary>
        public void Stall(string term, Task<GenericRequestStepResult<GenericRequestPartOption>> answer) =>
            _stalled[term] = answer;

        /// <summary>Completes when a read reaches the seam.</summary>
        public Task WaitForReadAsync() => _asked.WaitAsync(TimeSpan.FromSeconds(10));

        public async Task<GenericRequestPartCompletions> ReadCompletionsAsync(
            string term,
            CancellationToken cancellationToken = default)
        {
            Asked.Add(term);
            _asked.Release();

            var answer = _stalled.TryGetValue(term, out var stalled)
                ? await stalled.ConfigureAwait(false)
                : GenericRequestStepResult<GenericRequestPartOption>.Populated(
                    (GenericRequestPartOption[])[Part(term)],
                    DateTimeOffset.UtcNow);

            return GenericRequestPartCompletionsTest.From(answer);
        }

        public Task<GenericRequestStepResult<GenericRequestSequenceOption>> ReadSequencesAsync(
            string partNumber,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(GenericRequestStepResult<GenericRequestSequenceOption>.Empty(DateTimeOffset.UtcNow));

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
