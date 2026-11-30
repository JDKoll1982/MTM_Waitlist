using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Data.Services;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Core.Services;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The part step's two reads (026 PERF-002, FR-009): the plant system's completion read and the WIP floor's match
/// read start together, the step completes after the slower one, and the three answers that must not be confused
/// stay apart.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a clock.</b> "Completes after the slower read rather than the sum" is a statement about time, so the only
/// honest evidence is time: both doubles are held for the same <see cref="s_readDelay"/>, and a step that awaited
/// them one after the other would take about twice as long as the bound asserted here. The bound is generous
/// enough to survive a loaded machine and still far below the sequential cost, so it fails when the reads are
/// serialised and passes when they are not.
/// </para>
/// <para>
/// <b>What is not confused with what.</b> A null Visual answer is not an empty one, and an empty Visual answer is
/// an answer: a reachable plant system that knows no matching part must not be reported as unavailable, because
/// that would offer a retry for a question that was answered.
/// </para>
/// </remarks>
[TestClass]
public sealed class GenericRequestPartReadConcurrencyTests
{
    private static readonly TimeSpan s_readDelay = TimeSpan.FromMilliseconds(400);

    [TestMethod]
    public async Task Service_GenericRequestPartReadConcurrencyTests_Completions_CompleteAfterTheSlowerReadNotTheSum()
    {
        var service = CreateService(
            visual: () => AnswerVisualAfterDelay("PART-1"),
            floor: () => AnswerFloorAfterDelay("PART-2"));

        var stopwatch = Stopwatch.StartNew();
        var result = await service.ReadCompletionsAsync("part");
        stopwatch.Stop();

        Assert.AreEqual(GenericRequestPresentation.Populated, result.Presentation);

        // Two 400 ms reads that overlap finish in about 400 ms; serialised they cost about 800 ms. The bound sits
        // well above one read and well below two, so scheduling noise cannot flip it.
        var sequentialCost = s_readDelay + s_readDelay;
        var bound = TimeSpan.FromTicks((long)(sequentialCost.Ticks * 0.85));
        Assert.IsTrue(
            stopwatch.Elapsed < bound,
            $"The part step took {stopwatch.ElapsedMilliseconds} ms; two overlapped {s_readDelay.TotalMilliseconds} ms"
            + $" reads should finish near {s_readDelay.TotalMilliseconds} ms and well under the sequential"
            + $" {sequentialCost.TotalMilliseconds} ms (FR-009).");
    }

    [TestMethod]
    public async Task Service_GenericRequestPartReadConcurrencyTests_Completions_AnUnansweredVisualReadReportsUnavailable()
    {
        var service = CreateService(
            visual: () => throw new InvalidOperationException("The plant system could not be read."),
            floor: () => AnswerFloorAfterDelay("PART-2"));

        var result = await service.ReadCompletionsAsync("part");

        Assert.AreEqual(
            GenericRequestPresentation.Unavailable,
            result.Presentation,
            "A plant read that failed proves nothing about the part, so the step offers a retry rather than an answer.");
    }

    [TestMethod]
    public async Task Service_GenericRequestPartReadConcurrencyTests_Completions_AnUnansweredFloorReadReportsUnavailable()
    {
        var service = CreateService(
            visual: () => AnswerVisualAfterDelay("PART-1"),
            floor: () => throw new InvalidOperationException("The floor could not be read."));

        var result = await service.ReadCompletionsAsync("part");

        Assert.AreEqual(
            GenericRequestPresentation.Unavailable,
            result.Presentation,
            "Only one of the two systems answering is not an answer to 'which parts complete this term'.");
    }

    [TestMethod]
    public async Task Service_GenericRequestPartReadConcurrencyTests_Completions_AReachableVisualReadOfZeroRowsIsAnAnswer()
    {
        // The plant system answered, and its answer was that it knows no matching part. That is an answer, so the
        // step must not fall through to the mirror and must not offer a retry.
        var service = CreateService(
            visual: () => Task.FromResult<IReadOnlyList<VisualPartMatchesRow>>(Array.Empty<VisualPartMatchesRow>()),
            floor: () => AnswerFloorAfterDelay("PART-2"));

        var result = await service.ReadCompletionsAsync("part");

        Assert.AreNotEqual(
            GenericRequestPresentation.Unavailable,
            result.Presentation,
            "An empty live answer is an answer, not a failed read (FR-009).");
        Assert.AreEqual(GenericRequestPresentation.Populated, result.Presentation);
        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("PART-2", result.Items[0].PartNumber);
    }

    // ── Fixtures ────────────────────────────────────────────────────────────────────────────────────────────

    private static GenericRequestPartData CreateService(
        Func<Task<IReadOnlyList<VisualPartMatchesRow>>> visual,
        Func<Task<IReadOnlyList<Dictionary<string, object?>>>> floor)
    {
        return new GenericRequestPartData(
            new StubVisualShape<VisualPartMatchesRequest, VisualPartMatchesRow>(visual),
            new StubVisualShape<VisualPartSequencesRequest, VisualPartSequencesRow>(UnusedRead<VisualPartSequencesRow>()),
            new StubVisualShape<VisualPartSequenceStateRequest, VisualPartSequenceStateRow>(UnusedRead<VisualPartSequenceStateRow>()),
            new StubVisualShape<VisualPartWarehouseQuantitiesRequest, VisualPartWarehouseQuantitiesRow>(UnusedRead<VisualPartWarehouseQuantitiesRow>()),
            new WipFloorInventoryService(new StubReviewedQueueScriptReader(floor)));
    }

    private static Func<Task<IReadOnlyList<T>>> UnusedRead<T>() =>
        () => Task.FromResult<IReadOnlyList<T>>(Array.Empty<T>());

    private static async Task<IReadOnlyList<VisualPartMatchesRow>> AnswerVisualAfterDelay(string partNumber)
    {
        await Task.Delay(s_readDelay).ConfigureAwait(false);
        return new[] { new VisualPartMatchesRow { PartNumber = partNumber, Description = "A part" } };
    }

    private static async Task<IReadOnlyList<Dictionary<string, object?>>> AnswerFloorAfterDelay(string partNumber)
    {
        await Task.Delay(s_readDelay).ConfigureAwait(false);
        return new[] { new Dictionary<string, object?> { ["PartNumber"] = partNumber } };
    }

    private sealed class StubVisualShape<TRequest, TRow>(Func<Task<IReadOnlyList<TRow>>> read)
        : IVisualReadFallback<TRequest, TRow>
    {
        public Task<IReadOnlyList<TRow>> ReadAsync(TRequest request, CancellationToken cancellationToken = default) =>
            read();

        public Task<CachedReadResult<IReadOnlyList<TRow>>> ReadWithProvenanceAsync(
            TRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The part step reads without asking which source answered.");
    }

    private sealed class StubReviewedQueueScriptReader(Func<Task<IReadOnlyList<Dictionary<string, object?>>>> read)
        : IReviewedQueueScriptReader
    {
        public Task<IReadOnlyList<Dictionary<string, object?>>?> ExecuteReviewedScriptQueryAsync(
            string reviewedScriptName,
            IReadOnlyDictionary<string, object?> parameters,
            CancellationToken cancellationToken = default) =>
            read().ContinueWith<IReadOnlyList<Dictionary<string, object?>>?>(
                task => task.GetAwaiter().GetResult(),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
    }
}
