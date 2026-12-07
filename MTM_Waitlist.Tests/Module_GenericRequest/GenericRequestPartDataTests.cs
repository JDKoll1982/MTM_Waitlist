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
                        ("CommodityCode", "M Matl Coil"),
                        ("WarehouseQuantity", 12m)),
                ])
                : VisualQueryOutcome.Ok([]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[Row(("PartNumber", "200-BBB"))]);

        var result = await partData.ReadCompletionsAsync("10");

        Assert.AreEqual(1, result.Visual.Count);
        Assert.AreEqual("100-AAA", result.Visual.Items[0].PartNumber);
        Assert.AreEqual("Bracket", result.Visual.Items[0].Description);
        Assert.AreEqual(SequenceSource.VisualOwnPart, result.Visual.Items[0].Source);
        Assert.AreEqual("RM_PRESS", result.Visual.Items[0].ProductCode, "the plant's product code travels with the row");
        Assert.AreEqual("M Matl Coil", result.Visual.Items[0].CommodityCode, "the plant's commodity code travels with the row");
        Assert.IsTrue(result.Visual.Items[0].HasClassification, "so the part step can say what kind of part this is");
        Assert.AreEqual(
            12m,
            result.Visual.Items[0].QuantityOnHand,
            "the card states the part's on-hand figure, which travels on the same read");
        Assert.AreEqual("200-BBB", result.Wip.Items[0].PartNumber, "the floor's own answer is kept in its own column");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_WipCompletionsComeFromTheFloorAndCarryNoClassification()
    {
        var partData = Create(
            // Both systems are asked on every term: the step draws them as two columns, so the floor's answer is not
            // taken in place of Visual's.
            _ => VisualQueryOutcome.Ok((System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[Row(("PartNumber", "100-AAA"))]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[Row(("PartNumber", "200-BBB"))]);

        var result = await partData.ReadCompletionsAsync("200");

        Assert.AreEqual(1, result.Wip.Count);
        Assert.AreEqual("200-BBB", result.Wip.Items[0].PartNumber);
        Assert.AreEqual(SequenceSource.WipFloor, result.Wip.Items[0].Source);
        Assert.IsFalse(
            result.Wip.Items[0].HasClassification,
            "the floor holds numbers, not the plant's part master, so the kind is unknown rather than guessed");
        Assert.AreEqual(1, result.Visual.Count, "and Visual's answer is drawn beside it");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_ANumberBothSystemsHold_IsOfferedInBothColumns()
    {
        var partData = Create(
            _ => VisualQueryOutcome.Ok(
                (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[Row(("PartNumber", "21-28841-006"), ("Description", "Bracket"))]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[Row(("PartNumber", "21-28841-006"), ("Operation", "10"))]);

        var result = await partData.ReadCompletionsAsync("21-2884");

        Assert.AreEqual(1, result.Visual.Count, "the part master's own record stays on the left");
        Assert.AreEqual(1, result.Wip.Count, "and the floor's record stays on the right");
        Assert.AreEqual(2, result.Count, "neither answer is folded into the other");
    }

    /// <summary>
    /// A sequence and an operation are the same thing in this flow, so the floor offers one card per operation the
    /// part is standing at, and each card's description is that operation's own name as Infor Visual records it
    /// (owner direction, 2026-12-07).
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_TheFloorOffersOneCardPerOperation_CarryingVisualsDescription()
    {
        var partData = Create(
            script => script.EndsWith("GetPartSequences.sql", StringComparison.OrdinalIgnoreCase)
                ? VisualQueryOutcome.Ok(
                    (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[
                        SequenceRow("20", "CNC LATHE", "R", "OwnPart", cancelledOnly: 0),
                        SequenceRow("30", "PRESS", "R", "OwnPart", cancelledOnly: 0),
                    ])
                : VisualQueryOutcome.Ok([]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[
                Row(("PartNumber", "200-BBB"), ("Operation", "20"), ("QuantityOnHand", 4m)),
                Row(("PartNumber", "200-BBB"), ("Operation", "30"), ("QuantityOnHand", 9m)),
                Row(("PartNumber", "200-BBB"), ("Operation", "20"), ("QuantityOnHand", 4m)),
            ]);

        var result = await partData.ReadCompletionsAsync("200");

        Assert.AreEqual(2, result.Wip.Count, "one card per operation, and the repeated row is one card");
        Assert.AreEqual("20", result.Wip.Items[0].Operation);
        Assert.AreEqual("CNC LATHE", result.Wip.Items[0].Description, "the operation's own Visual description");
        Assert.AreEqual(4m, result.Wip.Items[0].QuantityOnHand, "the floor's stock at that operation");
        Assert.AreEqual("30", result.Wip.Items[1].Operation);
        Assert.AreEqual("PRESS", result.Wip.Items[1].Description);
        Assert.AreEqual(9m, result.Wip.Items[1].QuantityOnHand, "each operation carries its own stock");
        Assert.IsTrue(result.Wip.Items[0].HasOperation, "the card says where the part stands");
    }

    /// <summary>
    /// A row whose operation is not a usable sequence number still names the part, so it is offered once for the part
    /// with no operation and no description rather than disappearing from the floor's column.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_AFloorRowWithNoOperation_IsOneCardForThePart()
    {
        var partData = Create(
            _ => VisualQueryOutcome.Ok([]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[
                Row(("PartNumber", "200-BBB"), ("Operation", "")),
                Row(("PartNumber", "200-BBB"), ("Operation", "")),
            ]);

        var result = await partData.ReadCompletionsAsync("200");

        Assert.AreEqual(1, result.Wip.Count);
        Assert.IsFalse(result.Wip.Items[0].HasOperation, "the card names the part and no operation");
        Assert.AreEqual(string.Empty, result.Wip.Items[0].Description, "and there is nothing to describe it from");
    }

    /// <summary>
    /// The description comes from Visual for that exact part and operation. When Visual has no row for the pair the
    /// card keeps its part and operation and leaves the description blank, rather than borrowing another sequence's.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_AFloorCardVisualCannotDescribe_KeepsTheCardAndLeavesTheDescriptionBlank()
    {
        var partData = Create(
            script => script.EndsWith("GetPartSequences.sql", StringComparison.OrdinalIgnoreCase)
                ? VisualQueryOutcome.Ok(
                    (System.Collections.Generic.IReadOnlyDictionary<string, object?>[])[
                        SequenceRow("20", "CNC LATHE", "R", "OwnPart", cancelledOnly: 0),
                    ])
                : VisualQueryOutcome.Ok([]),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[
                Row(("PartNumber", "200-BBB"), ("Operation", "90")),
            ]);

        var result = await partData.ReadCompletionsAsync("200");

        Assert.AreEqual(1, result.Wip.Count, "the floor's card is still offered");
        Assert.AreEqual("90", result.Wip.Items[0].Operation);
        Assert.AreEqual(
            string.Empty,
            result.Wip.Items[0].Description,
            "Visual holds nothing for operation 90 of this part, so the card states none rather than another's");
    }

    /// <summary>
    /// A Visual read that fails costs the floor cards their descriptions and nothing else: the floor's own answer is
    /// live, and hiding it because the other system is down would take away parts the plant still holds.
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_AVisualFailureOnlyBlanksTheFloorCardsDescriptions()
    {
        var partData = Create(
            _ => VisualQueryOutcome.Unreachable("the plant system is down"),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[
                Row(("PartNumber", "200-BBB"), ("Operation", "20")),
            ]);

        var result = await partData.ReadCompletionsAsync("200");

        Assert.IsTrue(result.IsVisualUnavailable, "Visual's own column says its read failed");
        Assert.AreEqual(1, result.Wip.Count, "the floor's card is still offered");
        Assert.AreEqual(string.Empty, result.Wip.Items[0].Description);
    }

    /// <summary>
    /// Every Visual read the part step makes answers from the <c>mtm_mock</c> mirror when the probe has settled that
    /// the plant system cannot be reached, so the whole step — the two columns, the sequences and the quantity —
    /// works off the mirror without a single connect attempt (FR-002, FR-004, FR-017).
    /// </summary>
    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_TheWholePartStepAnswersFromTheMirror_WhenVisualIsSettledUnreachable()
    {
        var executor = new FakeVisualQueryExecutor(VisualQueryOutcome.Ok([]));
        var mirror = new StubMirrorStore(
            ("sp_visual_part_matches_get",
                (System.Collections.Generic.Dictionary<string, object?>[])[
                    Row(("PartNumber", "13272-3994"), ("Description", "Plate"), ("ProductCode", "FG_PRESS"), ("CommodityCode", "E Stamped Item"), ("WarehouseQuantity", 42m)),
                ]),
            ("sp_visual_part_sequences_get",
                (System.Collections.Generic.Dictionary<string, object?>[])[SequenceRow("20", "CNC LATHE", "C", "OwnPart", cancelledOnly: 0, isLastOperation: 1)]),
            ("sp_visual_part_sequence_state_get",
                (System.Collections.Generic.Dictionary<string, object?>[])[Row(("OperationStatus", "C"), ("IsLastOperation", 1), ("NextResource", ""))]),
            ("sp_visual_part_warehouse_quantities_get",
                (System.Collections.Generic.Dictionary<string, object?>[])[Row(("PartNumber", "13272-3994"), ("WarehouseQuantity", 42m))]));

        var partData = GenericRequestReadShapes.PartData(
            executor,
            new WipFloorInventoryService(new StubMySqlHelperServer([])),
            new StubVisualReachability(VisualReadStatus.Cached),
            mirror);

        var completions = await partData.ReadCompletionsAsync("13272");
        var sequences = await partData.ReadSequencesAsync("13272-3994");
        var quantity = await partData.ReadQuantityAsync("13272-3994", "20");
        var partWide = await partData.ReadPartQuantityAsync("13272-3994");

        Assert.AreEqual("13272-3994", completions.Visual.Items[0].PartNumber, "the part column answers from the mirror");
        Assert.AreEqual(42m, completions.Visual.Items[0].QuantityOnHand, "and carries the mirror's on-hand figure");
        Assert.AreEqual("20", sequences.Items[0].Sequence, "the sequence list answers from the mirror");
        Assert.AreEqual(42m, quantity.Figure, "the sequence's quantity answers from the mirror");
        Assert.AreEqual(42m, partWide.Figure, "and so does the part-wide total");
        Assert.AreEqual(
            0,
            executor.ExecuteCount,
            "the probe's verdict is honoured, so not one read spends a connect attempt rediscovering it");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_AnUnreachableVisual_LeavesTheFloorsPartsOnScreen()
    {
        var partData = Create(
            _ => VisualQueryOutcome.Unreachable("the plant system is down"),
            floorRows: (System.Collections.Generic.Dictionary<string, object?>[])[Row(("PartNumber", "200-BBB"))]);

        var result = await partData.ReadCompletionsAsync("200");

        Assert.IsTrue(result.IsVisualUnavailable, "the failed column says its own read failed");
        Assert.AreEqual(GenericRequestPresentation.Populated, result.Presentation, "the other column is still an answer");
        Assert.AreEqual("200-BBB", result.Wip.Items[0].PartNumber, "so the floor's parts stay on screen");
    }

    [TestMethod]
    public async Task Audit_GenericRequestPartDataTests_BothSystemsDownIsTheOnlyUnavailableStep()
    {
        var partData = Create(
            _ => VisualQueryOutcome.Unreachable("the plant system is down"),
            floorRows: null);

        var result = await partData.ReadCompletionsAsync("200");

        Assert.IsTrue(result.IsUnavailable, "neither system answered, so the step offers the retry rather than a miss");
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

        var result = await partData.ReadCompletionsAsync("100");

        Assert.AreEqual(
            GenericRequestPresentation.Populated,
            result.Presentation,
            "the mirror answers the completions when the plant system cannot be reached, as the work-order flow does");
        Assert.AreEqual("100-AAA", result.Visual.Items[0].PartNumber);
        Assert.AreEqual("Bracket", result.Visual.Items[0].Description);
        CollectionAssert.Contains(
            mirror.Reads,
            "sp_visual_part_matches_get",
            "Visual's completions come from the mirror when the plant system cannot be reached");
        CollectionAssert.Contains(
            mirror.Reads,
            "sp_visual_part_sequences_get",
            "and so does the floor card's operation description, so the whole part step answers off the mirror");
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

        var result = await partData.ReadCompletionsAsync("100");

        Assert.IsTrue(
            result.IsVisualUnavailable,
            "the probe already knows the source cannot be reached, so Visual's column says so (FR-017)");
        Assert.AreEqual(
            0,
            executor.ExecuteCount,
            "the answer is the probe's, so no connect attempt is spent rediscovering it");
    }

    private static GenericRequestPartData Create(
        Func<string, VisualQueryOutcome> visual,
        IReadOnlyList<Dictionary<string, object?>>? floorRows)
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
    /// <remarks>A null row list answers as a script the floor cannot run, which is the unavailable floor.</remarks>
    internal sealed class StubMySqlHelperServer : IMySqlHelperServer, IReviewedQueueScriptReader
    {
        private readonly IReadOnlyList<Dictionary<string, object?>>? _rows;

        public StubMySqlHelperServer(IReadOnlyList<Dictionary<string, object?>>? rows) => _rows = rows;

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
