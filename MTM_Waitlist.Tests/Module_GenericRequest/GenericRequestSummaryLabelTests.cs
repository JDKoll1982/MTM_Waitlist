using System.Xml.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.ViewModels;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

[TestClass]
public sealed class GenericRequestSummaryLabelTests
{
    [TestMethod]
    public void SummaryPage_LabelCardAndPrintButton_UidsResolveInModuleResources()
    {
        var root = RepositoryPatternScan.FindRepositoryRoot();
        var markup = XDocument.Load(Path.Combine(root, @"MTM_Waitlist.GenericRequest\Views\GenericRequestSummaryPage.xaml"));
        var resources = XDocument
            .Load(Path.Combine(root, @"MTM_Waitlist.GenericRequest\Strings\en-us\Resources.resw"))
            .Root!
            .Elements("data")
            .Select(element => (string)element.Attribute("name")!)
            .ToHashSet(StringComparer.Ordinal);

        var uids = markup
            .Descendants()
            .Select(element => (string?)element.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Uid"))
            .Where(uid => uid is "GenericRequest_Summary_LabelCard" or "GenericRequest_Summary_PrintLabelButton")
            .ToArray();

        Assert.AreEqual(2, uids.Length, "The summary page must carry the label card heading and print button uids.");
        Assert.IsTrue(resources.Contains("GenericRequest_Summary_LabelCard.Text"));
        Assert.IsTrue(resources.Contains("GenericRequest_Summary_PrintLabelButton.Content"));
    }

    [TestMethod]
    public async Task LoadAsync_PickupWithPart_ShowsLabelCardAndResolvesContext()
    {
        var labelService = new StubLabelService { Resolution = Finished() };
        var viewModel = Create(viewModelDraft =>
        {
            viewModelDraft.Category = "Pickup";
            viewModelDraft.ItemCode = "pickup-fg";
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
    [DataRow("pickup-coil", DisplayName = "a coil or flatstock pickup")]
    [DataRow("pickup-component", DisplayName = "a component pickup")]
    [DataRow("pickup-die", DisplayName = "a die pickup")]
    public async Task LoadAsync_NonProductPickupWithPart_HidesLabelCard(string itemCode)
    {
        var viewModel = Create(viewModelDraft =>
        {
            viewModelDraft.Category = "Pickup";
            viewModelDraft.ItemCode = itemCode;
            viewModelDraft.PartNumber = "PART-100";
        }, new StubLabelService { Resolution = Finished() });

        await viewModel.LoadAsync();

        Assert.IsFalse(viewModel.IsLabelCardVisible, $"`{itemCode}` moves material, not the finished product, so it carries no label card.");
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
            viewModelDraft.ItemCode = "pickup-fg";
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
