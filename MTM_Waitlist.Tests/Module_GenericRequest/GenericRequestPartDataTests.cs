using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Data.Services;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The live part answer: completions drawn from the system the requester chose, carrying the plant's own
/// classification, and the merged sequence list (017-generic-wc-stated-part FR-001, FR-004, FR-005, FR-006).
/// </summary>
[TestClass]
public sealed class GenericRequestPartDataTests
{
    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_VisualCompletionsCarryThePlantsClassification()
    {
        var partData = Create(
            script => script.EndsWith("GetPartMatches.sql", StringComparison.OrdinalIgnoreCase)
                ? VisualQueryOutcome.Ok((System.Collections.Generic.IReadOnlyDictionary<string, object?>[])
                [
                    Row(
                        ("PartNumber", "100-AAA"),
                        ("Description", "Bracket"),
                        ("ProductCode", "RM_PRESS"),
                        ("CommodityCode", "M Matl Coil")),
                ])
                : VisualQueryOutcome.Ok([]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[Row(("PartNumber", "200-BBB"))]);

        var result = await partData.ReadCompletionsAsync("10", GenericRequestPartSystem.Visual);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("100-AAA", result.Items[0].PartNumber);
        Assert.AreEqual("Bracket", result.Items[0].Description);
        Assert.AreEqual(SequenceSource.VisualOwnPart, result.Items[0].Source);
        Assert.AreEqual("RM_PRESS", result.Items[0].ProductCode, "the plant's product code travels with the row");
        Assert.AreEqual("M Matl Coil", result.Items[0].CommodityCode, "the plant's commodity code travels with the row");
        Assert.IsTrue(result.Items[0].HasClassification, "so the part step can say what kind of part this is");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_WipCompletionsComeFromTheFloorAndCarryNoClassification()
    {
        var partData = Create(
            // The floor was chosen, so Visual is never asked; a Visual answer here would be a second plant read the
            // requester did not ask for.
            _ => VisualQueryOutcome.Ok((System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[Row(("PartNumber", "100-AAA"))]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[Row(("PartNumber", "200-BBB"))]);

        var result = await partData.ReadCompletionsAsync("200", GenericRequestPartSystem.Wip);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("200-BBB", result.Items[0].PartNumber);
        Assert.AreEqual(SequenceSource.WipFloor, result.Items[0].Source);
        Assert.IsFalse(
            result.Items[0].HasClassification,
            "the floor holds numbers, not the plant's part master, so the kind is unknown rather than guessed");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_AnUnreachableSourceMakesTheCompletionsUnavailableWhenThereIsNoMirror()
    {
        var partData = Create(
            _ => VisualQueryOutcome.Unreachable("the plant system is down"),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[Row(("PartNumber", "200-BBB"))]);

        var result = await partData.ReadCompletionsAsync("200", GenericRequestPartSystem.Visual);

        Assert.AreEqual(GenericRequestPresentation.Unavailable, result.Presentation);
        Assert.AreEqual(0, result.Count);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_AnUnreachableSourceIsAnsweredFromTheMirrorInsteadOfRefused()
    {
        var executor = new FakeVisualQueryExecutor((_, _) => VisualQueryOutcome.Unreachable("the plant system is down"));
        var mirror = new StubMirrorStore(
            ("sp_visual_part_matches_get", (System.Collections.Generic.Dictionary<string, object?>[])[Row(("PartNumber", "100-AAA"), ("Description", "Bracket"))]));

        var partData = GenericRequestReadShapes.PartData(
            executor,
            new WipFloorInventoryService(new StubMySqlHelperServer((System.Collections.Generic.Dictionary<string, object?>[])[Row(("PartNumber", "200-BBB"))])),
            mirror: mirror);

        var result = await partData.ReadCompletionsAsync("100", GenericRequestPartSystem.Visual);

        Assert.AreEqual(
            GenericRequestPresentation.Populated,
            result.Presentation,
            "the mirror answers the completions when the plant system cannot be reached, as the work-order flow does");
        Assert.AreEqual("100-AAA", result.Items[0].PartNumber);
        Assert.AreEqual("Bracket", result.Items[0].Description);
        CollectionAssert.AreEqual(new[] { "sp_visual_part_matches_get" }, mirror.Reads);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_TheSequencesAreAnsweredFromTheMirrorWhenThePlantSystemIsDown()
    {
        var executor = new FakeVisualQueryExecutor((_, _) => VisualQueryOutcome.Unreachable("the plant system is down"));
        var mirror = new StubMirrorStore(
            ("sp_visual_part_sequences_get",
            (System.Collections.Generic.Dictionary<string, object?>[])[
                Row(
                    ("Sequence", "020"),
                    ("Description", "CNC LATHE"),
                    ("OperationStatus", "R"),
                    ("IsLastOperation", 0),
                    ("NextResource", "GRIND"),
                    ("CancelledOnly", 0),
                    ("SequenceSource", "OwnPart")),
            ]));

        var partData = GenericRequestReadShapes.PartData(
            executor,
            new WipFloorInventoryService(new StubMySqlHelperServer([])),
            mirror: mirror);

        var result = await partData.ReadSequencesAsync("100-AAA");

        Assert.AreEqual(GenericRequestPresentation.Populated, result.Presentation);
        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("20", result.Items[0].Sequence, "a cached 020 is the same sequence as the floor's 20");
        Assert.AreEqual("GRIND", result.Items[0].NextResource, "the cached row still carries what the WIP tag prints");
        CollectionAssert.AreEqual(new[] { "sp_visual_part_sequences_get" }, mirror.Reads);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_ASequenceTwoSourcesNameAppearsOnceWithBothSources()
    {
        var partData = Create(
            script => script.EndsWith("GetPartSequences.sql", StringComparison.OrdinalIgnoreCase)
                ? VisualQueryOutcome.Ok(
                (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[
                    SequenceRow("20", "CNC LATHE", "R", "OwnPart", cancelledOnly: 0),
                ])
                : VisualQueryOutcome.Ok([]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[Row(("Sequence", "20"))]);

        var result = await partData.ReadSequencesAsync("100-AAA");

        Assert.AreEqual(1, result.Count);

        var sequence = result.Items[0];
        Assert.AreEqual("20", sequence.Sequence);
        Assert.AreEqual("CNC LATHE", sequence.Description);
        Assert.AreEqual("R", sequence.OperationStatus);
        CollectionAssert.AreEqual(
            new[] { SequenceSource.VisualOwnPart, SequenceSource.WipFloor },
            sequence.Sources.ToArray());
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_ASequenceCarriesTheNextResourceItsWipTagPrints()
    {
        var partData = Create(
            script => script.EndsWith("GetPartSequences.sql", StringComparison.OrdinalIgnoreCase)
                ? VisualQueryOutcome.Ok(
                (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[
                    SequenceRow("90", "ASSEMBLY", "R", "OwnPart", cancelledOnly: 0, isLastOperation: 0, nextResource: "Outside Service"),
                    SequenceRow("900", "FINAL", "R", "OwnPart", cancelledOnly: 0, isLastOperation: 1),
                ])
                : VisualQueryOutcome.Ok([]),
            floorRows: []);

        var result = await partData.ReadSequencesAsync("100-AAA");

        Assert.AreEqual(2, result.Count);
        Assert.IsFalse(result.Items[0].IsLastOperation, "an operation with a successor is not the finished good");
        Assert.AreEqual("Outside Service", result.Items[0].NextResource, "a WIP tag names the resource it goes to next");
        Assert.IsTrue(result.Items[1].IsLastOperation, "the last operation the order still has to run is the finished good");
        Assert.AreEqual(string.Empty, result.Items[1].NextResource, "the last operation has nowhere further to go");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_ACancelledOnlySequenceIsNotOffered()
    {
        var partData = Create(
            script => script.EndsWith("GetPartSequences.sql", StringComparison.OrdinalIgnoreCase)
                ? VisualQueryOutcome.Ok(
                (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[
                    SequenceRow("30", "PRESS", "X", "OwnPart", cancelledOnly: 1),
                ])
                : VisualQueryOutcome.Ok([]),
            floorRows: []);

        var result = await partData.ReadSequencesAsync("100-AAA");

        Assert.AreEqual(GenericRequestPresentation.Empty, result.Presentation);
        Assert.AreEqual(0, result.Count);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_AnOperationThatIsNotANumberIsNotASequence()
    {
        var partData = Create(
            _ => VisualQueryOutcome.Ok([]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[Row(("Sequence", "N/A"))]);

        var result = await partData.ReadSequencesAsync("100-AAA");

        Assert.AreEqual(0, result.Count);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_SequencesAreOrderedByNumber()
    {
        var partData = Create(
            _ => VisualQueryOutcome.Ok([]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[Row(("Sequence", "10")), Row(("Sequence", "9"))]);

        var result = await partData.ReadSequencesAsync("100-AAA");

        Assert.AreEqual("9", result.Items[0].Sequence);
        Assert.AreEqual("10", result.Items[1].Sequence);
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_TheSameNumberFromBothVisualRelationsKeepsBothSources()
    {
        var partData = Create(
            script => script.EndsWith("GetPartSequences.sql", StringComparison.OrdinalIgnoreCase)
                ? VisualQueryOutcome.Ok(
                (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[
                    SequenceRow("40", "MILL", "U", "OwnPart", cancelledOnly: 0),
                    SequenceRow("40", "MILL", "U", "Requirement", cancelledOnly: 0),
                ])
                : VisualQueryOutcome.Ok([]),
            floorRows: []);

        var result = await partData.ReadSequencesAsync("100-AAA");

        Assert.AreEqual(1, result.Count);
        CollectionAssert.AreEqual(
            new[] { SequenceSource.VisualOwnPart, SequenceSource.VisualRequirement },
            result.Items[0].Sources.ToArray());
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_ASettledUnreachableVerdictAnswersWithoutTouchingVisual()
    {
        var executor = new FakeVisualQueryExecutor(VisualQueryOutcome.Ok([]));
        var partData = GenericRequestReadShapes.PartData(
            executor,
            new WipFloorInventoryService(new StubMySqlHelperServer([])),
            new StubVisualReachability(VisualReadStatus.Cached));

        var result = await partData.ReadCompletionsAsync("100", GenericRequestPartSystem.Visual);

        Assert.AreEqual(
            GenericRequestPresentation.Unavailable,
            result.Presentation,
            "the probe already knows the source cannot be reached, so the read says so (FR-017)");
        Assert.AreEqual(
            0,
            executor.ExecuteCount,
            "the answer is the probe's, so no connect attempt is spent rediscovering it");
    }

    private static GenericRequestPartData Create(
        Func<string, VisualQueryOutcome> visual,
        IReadOnlyList<Dictionary<string, object?>> floorRows)
    {
        var executor = new FakeVisualQueryExecutor((script, _) => visual(script));
        var floor = new WipFloorInventoryService(new StubMySqlHelperServer(floorRows));
        return GenericRequestReadShapes.PartData(executor, floor);
    }

    internal static Dictionary<string, object?> Row(params (string Key, object? Value)[] values)
    {
        var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in values)
        {
            row[key] = value;
        }

        return row;
    }

    private static Dictionary<string, object?> SequenceRow(
        string sequence,
        string description,
        string status,
        string source,
        int cancelledOnly,
        int isLastOperation = 0,
        string nextResource = "") =>
        Row(
            ("Sequence", sequence),
            ("Description", description),
            ("OperationStatus", status),
            ("IsLastOperation", isLastOperation),
            ("NextResource", nextResource),
            ("SequenceSource", source),
            ("CancelledOnly", cancelledOnly));

    /// <summary>The floor's own store, answering the rows a test configured for every script it runs.</summary>
    internal sealed class StubMySqlHelperServer : IMySqlHelperServer, IReviewedQueueScriptReader
    {
        private readonly IReadOnlyList<Dictionary<string, object?>> _rows;

        public StubMySqlHelperServer(IReadOnlyList<Dictionary<string, object?>> rows) => _rows = rows;

        public Task<IReadOnlyList<Dictionary<string, object?>>> ExecuteStoredProcedureQueryAsync(
            string storedProcedureName,
            IReadOnlyDictionary<string, object?> parameters,
            MySqlDatabaseTarget databaseTarget,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Dictionary<string, object?>>>(Array.Empty<Dictionary<string, object?>>());

        public Task<int> ExecuteStoredProcedureNonQueryAsync(
            string storedProcedureName,
            IReadOnlyDictionary<string, object?> parameters,
            MySqlDatabaseTarget databaseTarget,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<IReadOnlyList<Dictionary<string, object?>>?> ExecuteReviewedScriptQueryAsync(
            string reviewedScriptName,
            IReadOnlyDictionary<string, object?> parameters,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Dictionary<string, object?>>?>(_rows);
    }
}
