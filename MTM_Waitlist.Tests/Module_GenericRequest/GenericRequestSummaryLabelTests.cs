using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.ViewModels;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Models;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

[TestClass]
public sealed class GenericRequestSummaryLabelTests
{
    [TestMethod]
    public async Task LoadAsync_PickupWithPart_ShowsLabelCardAndResolvesContext()
    {
        var labelService = new StubLabelService { Resolution = Finished() };
        var viewModel = Create(viewModelDraft =>
        {
            viewModelDraft.Category = "Pickup";
            viewModelDraft.ItemCode = "pickup-component";
            viewModelDraft.PartNumber = "PART-100";
            viewModelDraft.PartDescription = "Description";
            viewModelDraft.Sequence = "99";
            viewModelDraft.JobFill = GenericRequestJobFill.FromJob("WO-032516", "PART-100", "99");
        }, labelService);

        await viewModel.LoadAsync();

        Assert.IsTrue(viewModel.IsLabelCardVisible);
        Assert.IsTrue(viewModel.CanPrintLabel);
        Assert.AreEqual("Finished Part Label", viewModel.LabelTitleText);
        Assert.AreNotEqual(string.Empty, viewModel.LabelStatusText);
        Assert.IsNotNull(labelService.LastContext);
        Assert.AreEqual("PART-100", labelService.LastContext!.PartNumber);
        Assert.AreEqual("Description", labelService.LastContext.PartDescription);
        Assert.AreEqual("WO-032516", labelService.LastContext.WorkOrder);
        Assert.AreEqual("99", labelService.LastContext.Sequence);

        await viewModel.PrintLabelCommand.ExecuteAsync(null);
        Assert.AreEqual(1, labelService.PromptCount);
    }

    [TestMethod]
    public async Task LoadAsync_NonPickupOrPartlessPickup_HidesLabelCard()
    {
        var other = Create(viewModelDraft =>
        {
            viewModelDraft.Category = "Other";
            viewModelDraft.PartNumber = "PART-100";
        }, new StubLabelService { Resolution = Finished() });
        await other.LoadAsync();
        Assert.IsFalse(other.IsLabelCardVisible);

        var scrap = Create(viewModelDraft =>
        {
            viewModelDraft.Category = "Pickup";
            viewModelDraft.ItemCode = "pickup-scrap";
            viewModelDraft.PartNumber = string.Empty;
        }, new StubLabelService { Resolution = Finished() });
        await scrap.LoadAsync();
        Assert.IsFalse(scrap.IsLabelCardVisible);
    }

    [TestMethod]
    public async Task LoadAsync_UnavailableLabel_KeepsCardVisibleAndDisablesPrint()
    {
        var labelService = new StubLabelService
        {
            Resolution = new AigaLabelResolution
            {
                IsAvailable = false,
                UnavailableReason = AigaLabelUnavailableReason.NoConnectedOperation,
                PartNumber = "PART-100",
            },
        };
        var viewModel = Create(viewModelDraft =>
        {
            viewModelDraft.Category = "Pickup";
            viewModelDraft.PartNumber = "PART-100";
        }, labelService);

        await viewModel.LoadAsync();

        Assert.IsTrue(viewModel.IsLabelCardVisible);
        Assert.IsFalse(viewModel.CanPrintLabel);
        Assert.AreNotEqual(string.Empty, viewModel.LabelStatusText);

        await viewModel.PrintLabelCommand.ExecuteAsync(null);
        Assert.AreEqual(0, labelService.PromptCount);
    }

    private static GenericRequestSummaryViewModel Create(
        Action<GenericRequestDraft> configureDraft,
        IAigaLabelService labelService)
    {
        var navigator = new StubGenericRequestNavigator();
        navigator.GoTo(GenericRequestStep.Summary);
        configureDraft(navigator.Draft);
        return new GenericRequestSummaryViewModel(new StubGenericRequestStepData(), navigator, labelService);
    }

    private static AigaLabelResolution Finished() => new()
    {
        IsAvailable = true,
        Kind = AigaLabelKind.FinishedPart,
        PartNumber = "PART-100",
        WorkOrderType = "W",
        WorkOrderBaseId = "WO-032516",
        WorkOrderLotId = "1",
        WorkOrderSplitId = "0",
        WorkOrderSubId = "0",
        Sequence = "99",
    };

    private sealed class StubLabelService : IAigaLabelService
    {
        public AigaLabelResolution? Resolution { get; init; }

        public AigaLabelContext? LastContext { get; private set; }

        public int PromptCount { get; private set; }

        public Task<AigaLabelResolution> ResolveAsync(
            AigaLabelContext context,
            CancellationToken cancellationToken = default)
        {
            LastContext = context;
            return Task.FromResult(Resolution ?? new AigaLabelResolution { IsAvailable = false, UnavailableReason = AigaLabelUnavailableReason.ReadFailed });
        }

        public Task<bool> ShowPrintPromptAsync(
            AigaLabelResolution resolution,
            CancellationToken cancellationToken = default)
        {
            PromptCount++;
            return Task.FromResult(true);
        }
    }
}
