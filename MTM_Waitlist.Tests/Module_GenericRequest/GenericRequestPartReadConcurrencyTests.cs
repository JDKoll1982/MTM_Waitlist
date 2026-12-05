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
/// The part step's reads (026 PERF-002, FR-009): the sequence list's plant read and floor read start together and
/// the step completes after the slower one; the completion read asks the system the requester chose first and the
/// other only when that answer was empty; and the three answers that must not be confused stay apart.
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
    public async Task Service_GenericRequestPartReadConcurrencyTests_Completions_OnlyTheChosenSystemIsAsked()
    {
        // The item step asked which system the number is looked up in, so the completion read asks that system alone.
        // A requester working from the floor is not offered a Visual number that happens to read the same, and the
        // step is not slowed by a second plant read whose answer would be thrown away.
        var visualAsks = 0;
        var floorAsks = 0;
        var service = CreateService(
            visual: () =>
            {
                visualAsks++;
                return AnswerVisualAfterDelay("PART-1");
            },
            floor: () =>
            {
                floorAsks++;
                return AnswerFloorAfterDelay("PART-2");
            });

        var visual = await service.ReadCompletionsAsync("part", GenericRequestPartSystem.Visual);
        Assert.AreEqual(GenericRequestPresentation.Populated, visual.Presentation);
        Assert.AreEqual("PART-1", visual.Items.Single().PartNumber);
        Assert.AreEqual(1, visualAsks, "the system the requester chose is the one asked");
        Assert.AreEqual(0, floorAsks, "the floor is not asked when the number is looked up in Visual");

        var floor = await service.ReadCompletionsAsync("part", GenericRequestPartSystem.Wip);
        Assert.AreEqual(GenericRequestPresentation.Populated, floor.Presentation);
        Assert.AreEqual("PART-2", floor.Items.Single().PartNumber);
        Assert.AreEqual(1, floorAsks, "the floor is asked when that is what the requester chose");
        Assert.AreEqual(1, visualAsks, "Visual is not asked again");
    }

    [TestMethod]
    public async Task Service_GenericRequestPartReadConcurrencyTests_Completions_AnUnansweredVisualReadReportsUnavailable()
    {
        var service = CreateService(
            visual: () => throw new InvalidOperationException("The plant system could not be read."),
            floor: () => AnswerFloorAfterDelay("PART-2"));

        var result = await service.ReadCompletionsAsync("part", GenericRequestPartSystem.Visual);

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

        var result = await service.ReadCompletionsAsync("part", GenericRequestPartSystem.Wip);

        Assert.AreEqual(
            GenericRequestPresentation.Unavailable,
            result.Presentation,
            "The floor could not answer, so the step offers a retry rather than claiming the number is unknown.");
    }

    [TestMethod]
    public async Task Service_GenericRequestPartReadConcurrencyTests_Completions_AReachableEmptyAnswer_OffersTheOtherSystemRows()
    {
        // The system asked answered, and its answer was that it knows no matching part. That is not a failed read —
        // the step must not offer a retry — but the number the requester is holding may still be one the other
        // system carries, so the other system is asked before the step says nothing matched. This is the behaviour
        // the die step already had: a term produces cards rather than an empty page (owner report, 2026-12-01).
        var service = CreateService(
            visual: () => Task.FromResult<IReadOnlyList<VisualPartMatchesRow>>(Array.Empty<VisualPartMatchesRow>()),
            floor: () => AnswerFloorAfterDelay("PART-2"));

        var result = await service.ReadCompletionsAsync("part", GenericRequestPartSystem.Visual);

        Assert.AreNotEqual(
            GenericRequestPresentation.Unavailable,
            result.Presentation,
            "An empty live answer is an answer, not a failed read (FR-009).");
        Assert.AreEqual(GenericRequestPresentation.Populated, result.Presentation);
        Assert.AreEqual(
            "PART-2",
            result.Items.Single().PartNumber,
            "the other system's number is offered rather than an empty page");
    }

    [TestMethod]
    public async Task Service_GenericRequestPartReadConcurrencyTests_Sequences_CompleteAfterTheSlowerReadRatherThanTheSum()
    {
        // The sequence list needs both reads, so both start at once: a step that awaited them one after the other
        // would take about twice s_readDelay. This is FR-009's "completes after the slower read".
        var service = CreateSequencesService(
            sequences: () => AnswerSequencesAfterDelay("10"),
            floor: () => AnswerFloorOperationAfterDelay("10"));

        var stopwatch = Stopwatch.StartNew();
        var result = await service.ReadSequencesAsync("PART-1");
        stopwatch.Stop();

        Assert.AreNotEqual(GenericRequestPresentation.Unavailable, result.Presentation);
        Assert.IsTrue(
            stopwatch.Elapsed >= TimeSpan.FromMilliseconds(350),
            $"the step cannot answer before the reads it waits for; it took {stopwatch.ElapsedMilliseconds} ms");
        Assert.IsTrue(
            stopwatch.Elapsed < TimeSpan.FromMilliseconds(700),
            $"the two reads must run together, so the step takes about one read's time and not two; it took {stopwatch.ElapsedMilliseconds} ms");
    }

    // ── Fixtures ────────────────────────────────────────────────────────────────────────────────────────────

    private static GenericRequestPartData CreateSequencesService(
        Func<Task<IReadOnlyList<VisualPartSequencesRow>>> sequences,
        Func<Task<IReadOnlyList<Dictionary<string, object?>>>> floor)
    {
        return new GenericRequestPartData(
            new StubVisualShape<VisualPartMatchesRequest, VisualPartMatchesRow>(UnusedRead<VisualPartMatchesRow>()),
            new StubVisualShape<VisualPartSequencesRequest, VisualPartSequencesRow>(sequences),
            new StubVisualShape<VisualPartSequenceStateRequest, VisualPartSequenceStateRow>(UnusedRead<VisualPartSequenceStateRow>()),
            new StubVisualShape<VisualPartWarehouseQuantitiesRequest, VisualPartWarehouseQuantitiesRow>(UnusedRead<VisualPartWarehouseQuantitiesRow>()),
            new WipFloorInventoryService(new StubReviewedQueueScriptReader(floor)));
    }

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

    private static async Task<IReadOnlyList<VisualPartSequencesRow>> AnswerSequencesAfterDelay(string sequence)
    {
        await Task.Delay(s_readDelay).ConfigureAwait(false);
        return new[]
        {
            new VisualPartSequencesRow
            {
                Sequence = sequence,
                Description = "Press",
                OperationStatus = "R",
                SequenceSource = "OwnPart"
            }
        };
    }

    private static async Task<IReadOnlyList<Dictionary<string, object?>>> AnswerFloorOperationAfterDelay(string sequence)
    {
        await Task.Delay(s_readDelay).ConfigureAwait(false);
        return new[] { new Dictionary<string, object?> { ["Sequence"] = sequence } };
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
