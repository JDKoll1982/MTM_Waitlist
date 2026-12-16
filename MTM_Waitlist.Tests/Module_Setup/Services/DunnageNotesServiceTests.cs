using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.Services;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;

namespace MTM_Waitlist.Tests.Module_Setup.Services;

[TestClass]
public sealed class DunnageNotesServiceTests
{
    private static readonly SetupDunnagePart[] s_parts =
    [
        new() { Id = "19", PartNumber = "Short Gaylords", WaitlistName = "Short Gaylords (>36 Inches)", DunnageTypeName = "Gaylords / Bulk Bins" },
        new() { Id = "21", PartNumber = "Tall Gaylords", WaitlistName = "Tall Gaylords  (<36 Inches)", DunnageTypeName = "Gaylords / Bulk Bins" },
    ];

    [TestMethod]
    public async Task Service_DunnageNotesServiceTests_Scan_MatchesTheSelectedOperationAndWorkOrderNotes()
    {
        var fallback = new StubNotesFallback(
            [new VisualWorkOrderNotesRow { NoteSource = "WorkOrder", NoteText = "Customer note" },
             new VisualWorkOrderNotesRow { NoteSource = "Operation", NoteText = "Packing Plan: 300 pcs per HALF gaylord" }]);
        var service = new DunnageNotesService(
            fallback,
            new StubDunnageWorkflowService(s_parts),
            new StubAliasService([new SetupDunnageAlias { Id = 1, DunnagePartId = 19, Alias = "HALF gaylord" }]));

        var result = await service.ScanAsync("WO-076573", "20");

        Assert.AreEqual(SetupWorkOrderNotesScanStatus.Matched, result.Status);
        Assert.AreEqual("WO-076573", fallback.LastRequest?.NormalizedWorkOrder);
        Assert.AreEqual("20", fallback.LastRequest?.SequenceNumber);
        Assert.IsTrue(result.Candidates.Any(candidate => candidate.Part.Id == "19" && candidate.Matches.Any(match => match.NoteSourceLabel == "Operation 20 note")));
    }

    [TestMethod]
    public async Task Service_DunnageNotesServiceTests_Scan_WithNoNotesSaysSoWithoutReadingTheCatalogue()
    {
        var workflow = new StubDunnageWorkflowService(s_parts);
        var service = new DunnageNotesService(new StubNotesFallback([]), workflow, new StubAliasService([]));

        var result = await service.ScanAsync("WO-076573", "20");

        Assert.AreEqual(SetupWorkOrderNotesScanStatus.NoNotes, result.Status);
        Assert.AreEqual(0, workflow.GetAllDunnagePartsCalls);
    }

    [TestMethod]
    public async Task Service_DunnageNotesServiceTests_Scan_WhenNoPartMatches_ExplainsWhereToAddAnAlias()
    {
        var service = new DunnageNotesService(
            new StubNotesFallback([new VisualWorkOrderNotesRow { NoteSource = "Operation", NoteText = "Inspection Plan ID: 0003227" }]),
            new StubDunnageWorkflowService(s_parts),
            new StubAliasService([]));

        var result = await service.ScanAsync("WO-076573", "20");

        Assert.AreEqual(SetupWorkOrderNotesScanStatus.NoMatches, result.Status);
        StringAssert.Contains(result.Message, "alias");
    }

    [TestMethod]
    public async Task Service_DunnageNotesServiceTests_Scan_WhenNotesReadFails_ReportsFailedNotNoMatches()
    {
        var service = new DunnageNotesService(
            new StubNotesFallback(new InvalidOperationException("Visual down")),
            new StubDunnageWorkflowService(s_parts),
            new StubAliasService([]));

        var result = await service.ScanAsync("WO-076573", "20");

        Assert.AreEqual(SetupWorkOrderNotesScanStatus.Failed, result.Status);
        Assert.IsFalse(result.HasCandidates);
    }

    [TestMethod]
    public async Task Service_DunnageNotesServiceTests_Scan_WhenAliasReadFails_StillMatchesPartNames()
    {
        var service = new DunnageNotesService(
            new StubNotesFallback([new VisualWorkOrderNotesRow { NoteSource = "Operation", NoteText = "Use 40X48 Size Skid" }]),
            new StubDunnageWorkflowService([new SetupDunnagePart { Id = "109", PartNumber = "40 x 48 Skids", DunnageTypeName = "Skids" }]),
            new StubAliasService(new InvalidOperationException("Aliases table missing")));

        var result = await service.ScanAsync("WO-076573", "20");

        Assert.AreEqual(SetupWorkOrderNotesScanStatus.Matched, result.Status);
        Assert.AreEqual("109", result.Candidates.Single().Part.Id);
    }

    private sealed class StubNotesFallback : IVisualReadFallback<VisualWorkOrderNotesRequest, VisualWorkOrderNotesRow>
    {
        private readonly IReadOnlyList<VisualWorkOrderNotesRow> _rows;
        private readonly Exception? _failure;

        public StubNotesFallback(IReadOnlyList<VisualWorkOrderNotesRow> rows, Exception? failure = null)
        {
            _rows = rows;
            _failure = failure;
        }

        public StubNotesFallback(Exception failure)
            : this([], failure)
        {
        }

        public VisualWorkOrderNotesRequest? LastRequest { get; private set; }

        public Task<IReadOnlyList<VisualWorkOrderNotesRow>> ReadAsync(VisualWorkOrderNotesRequest request, CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            if (_failure is not null)
            {
                throw _failure;
            }

            return Task.FromResult(_rows);
        }

        public Task<CachedReadResult<IReadOnlyList<VisualWorkOrderNotesRow>>> ReadWithProvenanceAsync(
            VisualWorkOrderNotesRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class StubDunnageWorkflowService : IDunnageWorkflowService
    {
        private readonly IReadOnlyList<SetupDunnagePart> _parts;

        public StubDunnageWorkflowService(IReadOnlyList<SetupDunnagePart> parts) => _parts = parts;

        public int GetAllDunnagePartsCalls { get; private set; }

        public Task<IReadOnlyList<SetupDunnagePart>> GetAllDunnagePartsAsync(CancellationToken cancellationToken = default)
        {
            GetAllDunnagePartsCalls++;
            return Task.FromResult(_parts);
        }

        public Task<IReadOnlyList<SetupDunnageType>> GetDunnageTypesAsync(string partNumber, string sequenceNumber, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SetupDunnageType>>([]);

        public Task<IReadOnlyList<SetupDunnagePart>> GetDunnagePartsAsync(string dunnageTypeId, string partNumber, string sequenceNumber, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SetupDunnagePart>>([]);

        public Task<SetupSelectionResult> AddDunnageTypeAsync(string typeName, CancellationToken cancellationToken = default)
            => Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> AddDunnagePartAsync(string dunnageTypeId, string partName, CancellationToken cancellationToken = default)
            => Task.FromResult(new SetupSelectionResult { Success = true });
    }

    private sealed class StubAliasService : IDunnageAliasService
    {
        private readonly IReadOnlyList<SetupDunnageAlias> _aliases;
        private readonly Exception? _failure;

        public StubAliasService(IReadOnlyList<SetupDunnageAlias> aliases, Exception? failure = null)
        {
            _aliases = aliases;
            _failure = failure;
        }

        public StubAliasService(Exception failure)
            : this([], failure)
        {
        }

        public Task<IReadOnlyList<SetupDunnageAlias>> GetAliasesAsync(CancellationToken cancellationToken = default) =>
            _failure is null ? Task.FromResult(_aliases) : throw _failure;

        public Task<SetupSelectionResult> AddAliasAsync(int dunnagePartId, string alias, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<SetupSelectionResult> RemoveAliasAsync(int aliasId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
