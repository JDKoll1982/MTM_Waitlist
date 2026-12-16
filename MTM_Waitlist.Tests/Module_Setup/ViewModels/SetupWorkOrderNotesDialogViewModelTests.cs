using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.ViewModels;

namespace MTM_Waitlist.Tests.Module_Setup.ViewModels;

[TestClass]
public sealed class SetupWorkOrderNotesDialogViewModelTests
{
    [TestMethod]
    public async Task ViewModel_SetupWorkOrderNotesDialogViewModelTests_Initialize_ShowsCandidatesAndCompleteReturnsOnlyCheckedParts()
    {
        var partA = new SetupDunnagePart { Id = "19", PartNumber = "Short Gaylords", WaitlistName = "Short Gaylords (>36 Inches)" };
        var partB = new SetupDunnagePart { Id = "21", PartNumber = "Tall Gaylords", WaitlistName = "Tall Gaylords (<36 Inches)" };
        var viewModel = new SetupWorkOrderNotesDialogViewModel(new StubNotesService(new SetupWorkOrderNotesScanResult
        {
            Status = SetupWorkOrderNotesScanStatus.Matched,
            Message = "Found 2 possible dunnage match(es).",
            Candidates =
            [
                new SetupDunnageNoteCandidate { Part = partA, MatchedText = "HALF gaylord", MatchKind = "Alias", NoteLine = "Packing Plan", NoteSourceLabel = "Operation 20 note" },
                new SetupDunnageNoteCandidate { Part = partB, MatchedText = "Gaylords", MatchKind = "Dunnage type", NoteLine = "Packing Plan", NoteSourceLabel = "Operation 20 note" },
            ],
        }));

        await viewModel.InitializeAsync("WO-076573", "20");
        Assert.AreEqual(2, viewModel.Candidates.Count);
        Assert.IsFalse(viewModel.HasSelection);

        viewModel.Candidates[0].IsSelected = true;
        Assert.IsTrue(viewModel.HasSelection);
        viewModel.Complete(true);

        Assert.AreEqual(1, viewModel.AcceptedParts?.Count);
        Assert.AreEqual("19", viewModel.AcceptedParts?[0].Id);
    }

    [TestMethod]
    public async Task ViewModel_SetupWorkOrderNotesDialogViewModelTests_Initialize_WithFailedScanShowsTheMessageAndNoCandidates()
    {
        var viewModel = new SetupWorkOrderNotesDialogViewModel(new StubNotesService(new SetupWorkOrderNotesScanResult
        {
            Status = SetupWorkOrderNotesScanStatus.Failed,
            Message = "The work order notes could not be read right now. Try again.",
        }));

        await viewModel.InitializeAsync("WO-076573", "20");

        Assert.AreEqual(0, viewModel.Candidates.Count);
        Assert.AreEqual("The work order notes could not be read right now. Try again.", viewModel.Message);
        Assert.IsFalse(viewModel.HasSelection);
    }

    private sealed class StubNotesService : ISetupDunnageNotesService
    {
        private readonly SetupWorkOrderNotesScanResult _result;

        public StubNotesService(SetupWorkOrderNotesScanResult result) => _result = result;

        public Task<SetupWorkOrderNotesScanResult> ScanAsync(string normalizedWorkOrder, string sequenceNumber, CancellationToken cancellationToken = default)
            => Task.FromResult(_result);
    }
}
