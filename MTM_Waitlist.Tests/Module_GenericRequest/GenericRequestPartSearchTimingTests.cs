using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.ViewModels;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The part box asks the plant once, when the requester is done: on Enter, which also states the part, or when the
/// box loses focus. The progress bar follows that read, and the newest answer is the one that draws (PERF-001).
/// </summary>
/// <remarks>
/// <para>
/// <b>The behaviour this pins.</b> The cards under the box used to change on every keystroke, which spent two reads
/// per typed character on questions nobody asked. They now follow Enter or the box losing focus (owner direction,
/// 2026-12-07). A read that is superseded — Enter followed by focus loss, say — is still discarded by its own
/// generation number rather than being allowed to repaint a newer answer.
/// </para>
/// <para>
/// The tests drive exactly what the page drives: <see cref="GenericRequestPartViewModel.NoteTypedTerm"/> for a typed
/// change, then <see cref="GenericRequestPartViewModel.SubmitSearchAsync"/> for Enter or
/// <see cref="GenericRequestPartViewModel.SearchOnFocusLostAsync"/> for focus loss.
/// </para>
/// </remarks>
[TestClass]
public sealed class GenericRequestPartSearchTimingTests
{
    [TestMethod]
    public void Audit_GenericRequestPartSearchTimingTests_TypingAloneAsksNothing()
    {
        var data = new RecordingPartData();
        var viewModel = Create(data);

        const string Term = "MTC123";
        for (var length = 1; length <= Term.Length; length++)
        {
            viewModel.NoteTypedTerm(Term[..length]);
        }

        CollectionAssert.AreEqual(
            Array.Empty<string>(),
            data.Asked.ToArray(),
            "a keystroke records the term and asks nothing: the read waits for Enter or focus loss");
        Assert.AreEqual(Term, viewModel.SearchText, "the typed term is the term the step holds");
        Assert.AreEqual(0, viewModel.Completions.Count);
        Assert.IsFalse(viewModel.IsSearching, "nothing is being asked, so no progress is drawn");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartSearchTimingTests_FocusLeavingTheBoxReadsTheTermOnceWithoutStatingIt()
    {
        var data = new RecordingPartData();
        var viewModel = Create(data);

        viewModel.NoteTypedTerm("MTC123");
        await viewModel.SearchOnFocusLostAsync();

        CollectionAssert.AreEqual(new[] { "MTC123" }, data.Asked.ToArray(), "the term on screen is asked about once");
        Assert.AreEqual("MTC123", viewModel.Completions.Single().PartNumber, "and its cards are drawn");
        Assert.IsNull(viewModel.AcceptedPart, "losing focus reads the term; it does not state the part");
        Assert.IsFalse(viewModel.IsSearching, "the progress bar goes when the read lands");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartSearchTimingTests_EnterReadsTheTermOnceAndStatesThePart()
    {
        var data = new RecordingPartData();
        var viewModel = Create(data);

        viewModel.NoteTypedTerm("MTC123");
        await viewModel.SubmitSearchAsync("MTC123");

        CollectionAssert.AreEqual(new[] { "MTC123" }, data.Asked.ToArray(), "Enter is one read, not one per keystroke");
        Assert.AreEqual("MTC123", viewModel.AcceptedPart?.PartNumber, "and it states the part the way a card click does");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartSearchTimingTests_TheProgressBarFollowsTheReadItBelongsTo()
    {
        var stalled = new TaskCompletionSource<GenericRequestStepResult<GenericRequestPartOption>>();
        var data = new RecordingPartData();
        data.Stall("MTC123", stalled.Task);
        var viewModel = Create(data);

        viewModel.NoteTypedTerm("MTC123");
        var read = viewModel.SearchOnFocusLostAsync();

        Assert.IsTrue(viewModel.IsSearching, "the bar is drawn while the plant is being asked");
        await data.WaitForReadAsync();

        stalled.SetResult(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            (GenericRequestPartOption[])[Part("MTC123")],
            DateTimeOffset.UtcNow));
        await read;

        Assert.IsFalse(viewModel.IsSearching, "and goes once the answer has been drawn");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartSearchTimingTests_AnAnswerThePlantAlreadyGaveCannotOverwriteTheNewerOne()
    {
        // A read the plant has already answered comes back as an answer, not as a cancellation: only its own
        // generation tells it apart from the answer that replaced it.
        var stalled = new TaskCompletionSource<GenericRequestStepResult<GenericRequestPartOption>>();
        var data = new RecordingPartData();
        data.Stall("MTC12", stalled.Task);

        var viewModel = Create(data);

        viewModel.NoteTypedTerm("MTC12");
        var older = viewModel.SearchOnFocusLostAsync();
        await data.WaitForReadAsync();

        viewModel.NoteTypedTerm("MTC1234567");
        await viewModel.SearchOnFocusLostAsync();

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

        var viewModel = Create(data);

        viewModel.NoteTypedTerm("MTC12");
        var older = viewModel.SearchOnFocusLostAsync();
        await data.WaitForReadAsync();

        viewModel.NoteTypedTerm(string.Empty);
        await viewModel.SearchOnFocusLostAsync();

        Assert.AreEqual(0, viewModel.Completions.Count, "an erased term has nothing to offer");
        Assert.IsFalse(viewModel.HasNoMatch, "an erased term is not a miss, it is no question");

        stalled.SetResult(GenericRequestStepResult<GenericRequestPartOption>.Populated(
            (GenericRequestPartOption[])[Part("MTC12")],
            DateTimeOffset.UtcNow));
        await older;

        Assert.AreEqual(0, viewModel.Completions.Count, "the erased term's answer cannot put its cards back");
    }

    private static GenericRequestPartViewModel Create(RecordingPartData data) =>
        new(data, new StubGenericRequestNavigator(), new StubPartClassificationProvider());

    private static GenericRequestPartOption Part(string partNumber) =>
        new(partNumber, string.Empty, SequenceSource.VisualOwnPart, QuantityOnHand: 5m);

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
