using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.ViewModels;

namespace MTM_Waitlist.Tests.Module_Setup.ViewModels;

[TestClass]
public sealed class SetupWorkOrderNoteViewerDialogViewModelTests
{
    [TestMethod]
    public void ViewModel_SetupWorkOrderNoteViewerDialogViewModelTests_Initialize_SplitsTheWorkOrderAndOperationNotesAndCarriesTheHighlightPhrases()
    {
        var candidate = new SetupDunnageNoteCandidate
        {
            Part = new SetupDunnagePart
            {
                Id = "19",
                PartNumber = "Short Gaylords",
                WaitlistName = "Short Gaylords (>36 Inches)",
            },
            Matches =
            [
                new SetupDunnageNoteMatch("HALF gaylord", "Alias", "Operation 20 note", "Packing Plan: 300 pcs per HALF gaylord"),
            ],
        };
        var notes = new[]
        {
            new SetupWorkOrderNote("Work order note", "Work order level note text"),
            new SetupWorkOrderNote("Operation 20 note", "Packing Plan: 300 pcs per HALF gaylord"),
        };

        var viewModel = new SetupWorkOrderNoteViewerDialogViewModel();
        viewModel.Initialize("WO-076573", "20", candidate, notes);

        Assert.AreEqual(1, viewModel.WorkOrderNotes.Count);
        Assert.AreEqual("Work order level note text", viewModel.WorkOrderNotes[0].Text);
        Assert.AreEqual(1, viewModel.OperationNotes.Count);
        Assert.AreEqual("Packing Plan: 300 pcs per HALF gaylord", viewModel.OperationNotes[0].Text);
        CollectionAssert.AreEqual(new[] { "HALF gaylord" }, viewModel.OperationNotes[0].HighlightPhrases.ToArray());
        Assert.AreEqual("WO-076573", viewModel.WorkOrderText);
        Assert.AreEqual("20", viewModel.SequenceText);
        Assert.AreEqual("Short Gaylords (>36 Inches)", viewModel.PartName);
        Assert.AreEqual("Short Gaylords", viewModel.PartNumber);
        Assert.IsTrue(viewModel.HasWorkOrderNotes);
        Assert.IsFalse(viewModel.HasNoWorkOrderNotes);
        Assert.IsTrue(viewModel.HasOperationNotes);
        Assert.IsFalse(viewModel.HasNoOperationNotes);
    }

    [TestMethod]
    public void ViewModel_SetupWorkOrderNoteViewerDialogViewModelTests_Initialize_WithOnlyOneKindOfNote_SaysTheOtherIsMissing()
    {
        var candidate = new SetupDunnageNoteCandidate
        {
            Part = new SetupDunnagePart { Id = "19", PartNumber = "Short Gaylords" },
            Matches = [new SetupDunnageNoteMatch("HALF gaylord", "Alias", "Work order note", "Packing Plan: HALF gaylord")],
        };

        var viewModel = new SetupWorkOrderNoteViewerDialogViewModel();
        viewModel.Initialize("WO-076573", "20", candidate, [new SetupWorkOrderNote("Work order note", "Packing Plan: HALF gaylord")]);

        Assert.IsTrue(viewModel.HasWorkOrderNotes);
        Assert.IsFalse(viewModel.HasOperationNotes);
        Assert.IsTrue(viewModel.HasNoOperationNotes);
    }
}
