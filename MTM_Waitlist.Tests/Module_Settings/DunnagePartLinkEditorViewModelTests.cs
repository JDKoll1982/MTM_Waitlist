using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Settings.ViewModels;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Shared.Services;

namespace MTM_Waitlist.Tests.Module_Settings;

[TestClass]
public sealed class DunnagePartLinkEditorViewModelTests
{
    private static readonly DunnageCataloguePart[] s_catalogue =
    [
        Part("19", "Short Gaylords", "Short Gaylords (>36 Inches)", "Gaylords / Bulk Bins"),
        Part("21", "Tall Gaylords", "Tall Gaylords (<36 Inches)", "Gaylords / Bulk Bins"),
        Part("109", "40 x 48 Skids", "40 x 48 Skids", "Pallets / Skids"),
        Part("120", "Corner Boards", "Corner Boards", "Pallets / Skids"),
        Part("500", "Not On Waitlist", string.Empty, "Pallets / Skids", waitlistItem: false),
    ];

    [TestMethod]
    public async Task ViewModel_DunnagePartLinkEditorViewModelTests_Load_ShowsWaitlistPartsAndTheSelectedSourcesLinks()
    {
        var links = new FakeLinkService(s_catalogue, [Link(1, 19, 109)]);
        var viewModel = new DunnagePartLinkEditorViewModel(links, new FakeCatalogueReader(s_catalogue));

        await viewModel.LoadAsync();
        viewModel.SelectSource(Option(19));

        StringAssert.Contains(viewModel.StatusMessage, "1 linked");
        CollectionAssert.AreEquivalent(
            new[] { 21, 109, 120 },
            viewModel.Candidates.Select(row => row.PartId).ToArray(),
            "The table leaves out the source itself and the part that is not a waitlist item.");
        Assert.IsTrue(
            viewModel.Candidates.Single(row => row.PartId == 109).IsLinked,
            "The configured link shows as a ticked box.");
        Assert.IsFalse(viewModel.Candidates.Single(row => row.PartId == 120).IsLinked);
        Assert.AreEqual("40 x 48 Skids", viewModel.LinkedParts.Single().LinkedDisplayName);
        Assert.AreEqual("Pallets / Skids", viewModel.LinkedParts.Single().LinkedDunnageTypeName);
        Assert.AreEqual("Short Gaylords", viewModel.SelectedSource?.DisplayText, "The picker shows the part number, not the waitlist name.");
        Assert.AreEqual("Short Gaylords", viewModel.SelectedSource?.ToString(), "A dropdown row renders the part number, not the record's fields.");
        Assert.AreEqual("Short Gaylords", viewModel.SourceSearchText);
    }

    [TestMethod]
    public async Task ViewModel_DunnagePartLinkEditorViewModelTests_Filter_FindsAPartByItsNamePartNumberOrCategory()
    {
        var viewModel = new DunnagePartLinkEditorViewModel(
            new FakeLinkService(s_catalogue),
            new FakeCatalogueReader(s_catalogue));
        await viewModel.LoadAsync();
        viewModel.SelectSource(Option(19));

        viewModel.FilterText = "skids";
        CollectionAssert.AreEquivalent(
            new[] { 109, 120 },
            viewModel.Candidates.Select(row => row.PartId).ToArray(),
            "Typing the category name lists the parts in that category.");

        viewModel.FilterText = "40x48";
        CollectionAssert.AreEquivalent(
            new[] { 109 },
            viewModel.Candidates.Select(row => row.PartId).ToArray(),
            "A part number typed without its spaces still finds the part.");

        viewModel.FilterText = "gaylord";
        CollectionAssert.AreEquivalent(
            new[] { 21 },
            viewModel.Candidates.Select(row => row.PartId).ToArray(),
            "The source is never listed as a part it could link to.");

        viewModel.FilterText = "corner boards";
        CollectionAssert.AreEquivalent(
            new[] { 120 },
            viewModel.Candidates.Select(row => row.PartId).ToArray(),
            "A part name typed with a space finds the part.");

        viewModel.FilterText = string.Empty;
        CollectionAssert.AreEquivalent(new[] { 21, 109, 120 }, viewModel.Candidates.Select(row => row.PartId).ToArray());
    }

    [TestMethod]
    public async Task ViewModel_DunnagePartLinkEditorViewModelTests_TickingABox_CreatesTheLinkAndClearingItRemovesTheLink()
    {
        var links = new FakeLinkService(s_catalogue);
        var viewModel = new DunnagePartLinkEditorViewModel(links, new FakeCatalogueReader(s_catalogue));
        await viewModel.LoadAsync();
        viewModel.ApplyPermission(true);
        viewModel.SelectSource(Option(19));

        var row = viewModel.Candidates.Single(candidate => candidate.PartId == 109);
        row.IsLinked = true;
        await viewModel.PendingChange;

        Assert.AreEqual(1, links.Links.Count, "Ticking a box creates the one-way link from the source to the part.");
        Assert.AreEqual(19, links.Links[0].SourceDunnagePartId);
        Assert.AreEqual(109, links.Links[0].LinkedDunnagePartId);
        Assert.IsTrue(row.IsLinked);
        Assert.AreEqual(1, viewModel.LinkedParts.Count, "The linked part's card appears beside the table.");
        Assert.AreEqual("Linked '40 x 48 Skids' to 'Short Gaylords (>36 Inches)'.", viewModel.StatusMessage);

        row.IsLinked = false;
        await viewModel.PendingChange;

        Assert.AreEqual(0, links.Links.Count, "Clearing the box removes the link.");
        Assert.IsFalse(row.IsLinked);
        Assert.AreEqual(0, viewModel.LinkedParts.Count);
    }

    [TestMethod]
    public async Task ViewModel_DunnagePartLinkEditorViewModelTests_TickingABox_IsRefusedWithoutPermission()
    {
        var links = new FakeLinkService(s_catalogue);
        var viewModel = new DunnagePartLinkEditorViewModel(links, new FakeCatalogueReader(s_catalogue));
        await viewModel.LoadAsync();
        viewModel.ApplyPermission(false);
        viewModel.SelectSource(Option(19));

        var row = viewModel.Candidates.Single(candidate => candidate.PartId == 109);
        row.IsLinked = true;
        await viewModel.PendingChange;

        Assert.AreEqual(0, links.Links.Count);
        Assert.IsFalse(row.IsLinked, "The box is put back as it was when the person may not change links.");
    }

    [TestMethod]
    public async Task ViewModel_DunnagePartLinkEditorViewModelTests_TickingABox_RevertsWhenTheSaveFails()
    {
        var links = new FakeLinkService(s_catalogue) { FailAdds = true };
        var viewModel = new DunnagePartLinkEditorViewModel(links, new FakeCatalogueReader(s_catalogue));
        await viewModel.LoadAsync();
        viewModel.ApplyPermission(true);
        viewModel.SelectSource(Option(19));

        var row = viewModel.Candidates.Single(candidate => candidate.PartId == 109);
        row.IsLinked = true;
        await viewModel.PendingChange;

        Assert.AreEqual(0, links.Links.Count);
        Assert.IsFalse(row.IsLinked);
        Assert.AreEqual("The link was not added.", viewModel.StatusMessage);
    }

    [TestMethod]
    public async Task ViewModel_DunnagePartLinkEditorViewModelTests_RemoveLinkCommand_RemovesTheCardAndNeedsPermission()
    {
        var links = new FakeLinkService(s_catalogue, [Link(1, 19, 109)]);
        var viewModel = new DunnagePartLinkEditorViewModel(links, new FakeCatalogueReader(s_catalogue));
        await viewModel.LoadAsync();
        viewModel.SelectSource(Option(19));

        viewModel.ApplyPermission(false);
        Assert.IsFalse(viewModel.RemoveLinkCommand.CanExecute(viewModel.LinkedParts[0]));

        viewModel.ApplyPermission(true);
        Assert.IsTrue(viewModel.RemoveLinkCommand.CanExecute(viewModel.LinkedParts[0]));
        await viewModel.RemoveLinkCommand.ExecuteAsync(viewModel.LinkedParts[0]);

        Assert.AreEqual(0, links.Links.Count, "The card's remove button deletes the link.");
        Assert.AreEqual(0, viewModel.LinkedParts.Count);
        Assert.IsFalse(viewModel.Candidates.Single(row => row.PartId == 109).IsLinked, "The table's box clears with the card.");
        Assert.AreEqual("Linked part removed.", viewModel.StatusMessage);
    }

    [TestMethod]
    public async Task ViewModel_DunnagePartLinkEditorViewModelTests_Counters_StateTheChosenPartItsLinkedCountAndTheRelationship()
    {
        var links = new FakeLinkService(s_catalogue, [Link(1, 19, 109)]);
        var viewModel = new DunnagePartLinkEditorViewModel(links, new FakeCatalogueReader(s_catalogue));

        await viewModel.LoadAsync();
        Assert.AreEqual("Choose a dunnage part above to see the parts it can link to.", viewModel.CandidatesSummary);
        Assert.AreEqual("Linked parts", viewModel.LinkedPartsHeader);
        Assert.AreEqual("No dunnage part chosen yet. Choose one above to see and edit its linked parts.", viewModel.RelationshipSummary);

        viewModel.SelectSource(Option(19));
        Assert.AreEqual("1 of 3 shown parts linked", viewModel.CandidatesSummary);
        Assert.AreEqual("Linked to Short Gaylords (1)", viewModel.LinkedPartsHeader);
        Assert.AreEqual(
            "When Short Gaylords is added in Setup, these parts are added with it: 40 x 48 Skids.",
            viewModel.RelationshipSummary);

        viewModel.FilterText = "skids";
        Assert.AreEqual("1 of 2 shown parts linked", viewModel.CandidatesSummary, "The counter follows the search filter.");

        var emptyViewModel = new DunnagePartLinkEditorViewModel(
            new FakeLinkService(s_catalogue),
            new FakeCatalogueReader(s_catalogue));
        await emptyViewModel.LoadAsync();
        emptyViewModel.SelectSource(Option(19));
        Assert.AreEqual("3 shown parts — nothing linked yet", emptyViewModel.CandidatesSummary);
        Assert.AreEqual("Linked to Short Gaylords (0)", emptyViewModel.LinkedPartsHeader);
        Assert.AreEqual(
            "Short Gaylords has no linked parts yet. Tick a part on the left to add one.",
            emptyViewModel.RelationshipSummary);
    }

    [TestMethod]
    public async Task ViewModel_DunnagePartLinkEditorViewModelTests_SourcePicker_OffersMatchingPartsAndSelectingFillsTheBox()
    {
        var viewModel = new DunnagePartLinkEditorViewModel(
            new FakeLinkService(s_catalogue),
            new FakeCatalogueReader(s_catalogue));
        await viewModel.LoadAsync();

        viewModel.UpdateSourceSuggestions("skid");
        CollectionAssert.AreEquivalent(
            new[] { 109, 120 },
            viewModel.SourceSuggestions.Select(part => part.PartId).ToArray(),
            "The source picker narrows the waitlist dunnage parts by name, part number or category.");

        CollectionAssert.AreEqual(
            new[] { "40 x 48 Skids", "Corner Boards" },
            viewModel.SourceSuggestions.Select(part => part.ToString()).ToArray(),
            "Each suggestion reads as the part's part number.");

        viewModel.SubmitSourceQuery("Short Gaylords (>36 Inches)");
        Assert.AreEqual(19, viewModel.SelectedSource?.PartId);
        Assert.AreEqual("Short Gaylords", viewModel.SourceSearchText, "The box shows the chosen part's part number.");
        Assert.AreEqual(0, viewModel.SourceSuggestions.Count, "Choosing a part closes the suggestions.");

        viewModel.SourceSearchText = "Short";
        Assert.IsNull(viewModel.SelectedSource, "Editing the box away from the chosen part clears the selection.");
        Assert.AreEqual(0, viewModel.Candidates.Count, "And the table empties with it.");
    }

    private static SetupDunnagePartLink Link(int id, int sourceDunnagePartId, int linkedDunnagePartId)
    {
        var source = s_catalogue.Single(part => part.Id == sourceDunnagePartId.ToString());
        var linked = s_catalogue.Single(part => part.Id == linkedDunnagePartId.ToString());
        return new SetupDunnagePartLink
        {
            Id = id,
            SourceDunnagePartId = sourceDunnagePartId,
            SourcePartNumber = source.PartNumber,
            SourceWaitlistName = source.WaitlistName,
            SourceDunnageTypeName = source.DunnageTypeName,
            LinkedDunnagePartId = linkedDunnagePartId,
            LinkedPartNumber = linked.PartNumber,
            LinkedWaitlistName = linked.WaitlistName,
            LinkedDunnageTypeName = linked.DunnageTypeName,
        };
    }

    private static DunnageCataloguePart Part(string id, string partNumber, string waitlistName, string typeName, bool waitlistItem = true) => new()
    {
        Id = id,
        PartNumber = partNumber,
        DisplayName = partNumber,
        WaitlistName = waitlistName,
        WaitlistItem = waitlistItem,
        DunnageTypeName = typeName,
    };

    private sealed class FakeCatalogueReader : IDunnageCatalogueReader
    {
        private readonly IReadOnlyList<DunnageCataloguePart> _parts;

        public FakeCatalogueReader(IReadOnlyList<DunnageCataloguePart> parts) => _parts = parts;

        public Task<IReadOnlyList<DunnageCataloguePart>> ReadAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_parts);
    }

    private sealed class FakeLinkService : IDunnagePartLinkService
    {
        private readonly IReadOnlyList<DunnageCataloguePart> _parts;
        private int _nextId;

        public FakeLinkService(IReadOnlyList<DunnageCataloguePart> parts, IEnumerable<SetupDunnagePartLink>? links = null)
        {
            _parts = parts;
            Links = links?.ToList() ?? [];
            _nextId = Links.Count == 0 ? 1 : Links.Max(link => link.Id) + 1;
        }

        public List<SetupDunnagePartLink> Links { get; }

        public bool FailAdds { get; set; }

        public Task<IReadOnlyList<SetupDunnagePartLink>> GetLinksAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SetupDunnagePartLink>>(Links.ToArray());

        public Task<SetupSelectionResult> AddLinkAsync(int sourceDunnagePartId, int linkedDunnagePartId, CancellationToken cancellationToken = default)
        {
            if (FailAdds)
            {
                return Task.FromResult(new SetupSelectionResult { Success = false, Message = "The link was not added." });
            }

            if (Links.Any(link => link.SourceDunnagePartId == sourceDunnagePartId && link.LinkedDunnagePartId == linkedDunnagePartId))
            {
                return Task.FromResult(new SetupSelectionResult { Success = false, Message = "That part is already linked to this one." });
            }

            var source = _parts.FirstOrDefault(part => part.Id == sourceDunnagePartId.ToString());
            var linked = _parts.FirstOrDefault(part => part.Id == linkedDunnagePartId.ToString());
            Links.Add(new SetupDunnagePartLink
            {
                Id = _nextId++,
                SourceDunnagePartId = sourceDunnagePartId,
                SourcePartNumber = source?.PartNumber ?? string.Empty,
                SourceWaitlistName = source?.WaitlistName ?? string.Empty,
                SourceDunnageTypeName = source?.DunnageTypeName ?? string.Empty,
                LinkedDunnagePartId = linkedDunnagePartId,
                LinkedPartNumber = linked?.PartNumber ?? string.Empty,
                LinkedWaitlistName = linked?.WaitlistName ?? string.Empty,
                LinkedDunnageTypeName = linked?.DunnageTypeName ?? string.Empty,
            });

            return Task.FromResult(new SetupSelectionResult
            {
                Success = true,
                Message = $"Linked '{linked?.WaitlistName}' to '{source?.WaitlistName}'.",
            });
        }

        public Task<SetupSelectionResult> RemoveLinkAsync(int linkId, CancellationToken cancellationToken = default)
        {
            var removed = Links.RemoveAll(link => link.Id == linkId);
            return Task.FromResult(new SetupSelectionResult
            {
                Success = removed > 0,
                Message = removed > 0 ? "Linked part removed." : "The link was not found.",
            });
        }
    }

    private static DunnageLinkPartOption Option(int partId)
    {
        var part = s_catalogue.Single(item => item.Id == partId.ToString());
        return new DunnageLinkPartOption(partId, part.WaitlistDisplayName, part.DunnageTypeName, part.PartNumber);
    }
}