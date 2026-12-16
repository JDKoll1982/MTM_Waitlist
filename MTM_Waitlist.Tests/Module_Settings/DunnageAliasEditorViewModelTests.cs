using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Settings.ViewModels;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Shared.Services;

namespace MTM_Waitlist.Tests.Module_Settings;

[TestClass]
public sealed class DunnageAliasEditorViewModelTests
{
    [TestMethod]
    public async Task ViewModel_DunnageAliasEditorViewModelTests_Load_ShowsAliasesAndWaitlistParts()
    {
        var aliases = new FakeAliasService(
        [
            new SetupDunnageAlias { Id = 1, DunnagePartId = 19, PartNumber = "Short Gaylords", WaitlistName = "Short Gaylords (>36 Inches)", DunnageTypeName = "Gaylords / Bulk Bins", Alias = "HALF gaylord" },
        ]);
        var viewModel = new DunnageAliasEditorViewModel(aliases, new FakeCatalogueReader());

        await viewModel.LoadAsync();

        Assert.AreEqual(1, viewModel.Aliases.Count);
        Assert.AreEqual("HALF gaylord", viewModel.Aliases[0].Alias);
        Assert.AreEqual(2, viewModel.Parts.Count);
        Assert.IsTrue(viewModel.HasAliases);
    }

    [TestMethod]
    public async Task ViewModel_DunnageAliasEditorViewModelTests_AddAlias_IsBlockedWithoutPermissionAndSavedWithIt()
    {
        var aliases = new FakeAliasService([]);
        var viewModel = new DunnageAliasEditorViewModel(aliases, new FakeCatalogueReader());
        await viewModel.LoadAsync();
        viewModel.SelectedPart = viewModel.Parts.Single(part => part.PartId == 19);
        viewModel.NewAlias = "HALF gaylord";

        viewModel.ApplyPermission(false);
        Assert.IsFalse(viewModel.AddAliasCommand.CanExecute(null));

        viewModel.ApplyPermission(true);
        Assert.IsTrue(viewModel.AddAliasCommand.CanExecute(null));
        await viewModel.AddAliasCommand.ExecuteAsync(null);

        Assert.AreEqual(1, aliases.Aliases.Count);
        Assert.AreEqual("HALF gaylord", aliases.Aliases[0].Alias);
        Assert.AreEqual("", viewModel.NewAlias);
        Assert.AreEqual("Alias 'HALF gaylord' added.", viewModel.StatusMessage);
    }

    [TestMethod]
    public async Task ViewModel_DunnageAliasEditorViewModelTests_RemoveAlias_RemovesTheChosenAlias()
    {
        var aliases = new FakeAliasService(
        [
            new SetupDunnageAlias { Id = 1, DunnagePartId = 19, PartNumber = "Short Gaylords", Alias = "HALF gaylord" },
        ]);
        var viewModel = new DunnageAliasEditorViewModel(aliases, new FakeCatalogueReader());
        viewModel.ApplyPermission(true);
        await viewModel.LoadAsync();

        await viewModel.RemoveAliasCommand.ExecuteAsync(viewModel.Aliases[0]);

        Assert.AreEqual(0, aliases.Aliases.Count);
        Assert.AreEqual(0, viewModel.Aliases.Count);
    }

    private sealed class FakeAliasService : IDunnageAliasService
    {
        public FakeAliasService(IReadOnlyList<SetupDunnageAlias> aliases) => Aliases = aliases.ToList();

        public List<SetupDunnageAlias> Aliases { get; }

        public Task<IReadOnlyList<SetupDunnageAlias>> GetAliasesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SetupDunnageAlias>>(Aliases.ToArray());

        public Task<SetupSelectionResult> AddAliasAsync(int dunnagePartId, string alias, CancellationToken cancellationToken = default)
        {
            Aliases.Add(new SetupDunnageAlias
            {
                Id = Aliases.Count + 1,
                DunnagePartId = dunnagePartId,
                Alias = alias.Trim(),
            });
            return Task.FromResult(new SetupSelectionResult { Success = true, Message = $"Alias '{alias.Trim()}' added." });
        }

        public Task<SetupSelectionResult> RemoveAliasAsync(int aliasId, CancellationToken cancellationToken = default)
        {
            Aliases.RemoveAll(item => item.Id == aliasId);
            return Task.FromResult(new SetupSelectionResult { Success = true, Message = "Alias removed." });
        }
    }

    private sealed class FakeCatalogueReader : IDunnageCatalogueReader
    {
        public Task<IReadOnlyList<DunnageCataloguePart>> ReadAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DunnageCataloguePart>>(
            [
                new DunnageCataloguePart { Id = "19", PartNumber = "Short Gaylords", WaitlistName = "Short Gaylords (>36 Inches)", WaitlistItem = true, DunnageTypeName = "Gaylords / Bulk Bins" },
                new DunnageCataloguePart { Id = "21", PartNumber = "Tall Gaylords", WaitlistName = "Tall Gaylords (<36 Inches)", WaitlistItem = true, DunnageTypeName = "Gaylords / Bulk Bins" },
            ]);
    }
}
