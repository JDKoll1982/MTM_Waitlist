using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.Services;
using MTM_Waitlist.Module_Waitlist.ViewModels;

namespace MTM_Waitlist.Tests.Module_Waitlist.ViewModels;

[TestClass]
public sealed class NewRequestSummaryLabelTests
{
    [TestMethod]
    public void OnNavigatedTo_PickupWithPart_ShowsLabelCardAndResolvesJobContext()
    {
        var labelService = new StubLabelService { Resolution = Finished() };
        var viewModel = CreateViewModel(labelService);
        var state = PickupState(
            RequestItemCatalog.FindById("pickup-fg"),
            "PART-100",
            RequestJobPartAvailability.None with { WorkOrder = "WO-032516", SequenceNumber = "99", JobPartNumber = "PART-100" });

        viewModel.OnNavigatedTo(state);

        Assert.IsTrue(viewModel.IsLabelCardVisible);
        Assert.IsTrue(viewModel.CanPrintLabel);
        Assert.AreEqual("Finished Part Label", viewModel.LabelTitleText);
        Assert.AreNotEqual(string.Empty, viewModel.LabelStatusText);
        Assert.IsNotNull(labelService.LastContext);
        Assert.AreEqual("PART-100", labelService.LastContext!.PartNumber);
        Assert.AreEqual("WO-032516", labelService.LastContext.WorkOrder);
        Assert.AreEqual("99", labelService.LastContext.Sequence);
        Assert.AreEqual("6229", labelService.LastContext.EmployeeNumber);
    }

    [TestMethod]
    public void OnNavigatedTo_PickupWithoutPart_HidesLabelCard()
    {
        var labelService = new StubLabelService { Resolution = Finished() };
        var viewModel = CreateViewModel(labelService);

        viewModel.OnNavigatedTo(PickupState(RequestItemCatalog.FindById("pickup-fg"), "NO-PART"));

        Assert.IsFalse(viewModel.IsLabelCardVisible);
        Assert.AreEqual(0, labelService.ResolveCount);
    }

    /// <summary>
    /// The production label is for the work center's finished product only: every pickup of that product shows the
    /// label card, and every pickup that moves material instead of the product does not.
    /// </summary>
    [TestMethod]
    [DataRow("pickup-fg", DisplayName = "finished goods")]
    [DataRow("pickup-ncm", DisplayName = "non-conforming stock")]
    [DataRow("pickup-wip", DisplayName = "work in process")]
    [DataRow("pickup-outside-service", DisplayName = "outside service")]
    public void OnNavigatedTo_FinishedProductPickupWithPart_ShowsLabelCard(string itemCode)
    {
        var labelService = new StubLabelService { Resolution = Finished() };
        var viewModel = CreateViewModel(labelService);

        viewModel.OnNavigatedTo(PickupState(
            RequestItemCatalog.FindById(itemCode),
            "PART-100",
            RequestJobPartAvailability.None with { JobPartNumber = "PART-100" }));

        Assert.IsTrue(viewModel.IsLabelCardVisible, $"`{itemCode}` picks up the finished product, so it carries the label card.");
        Assert.AreEqual(1, labelService.ResolveCount);
    }

    [TestMethod]
    [DataRow("pickup-coil", DisplayName = "a coil or flatstock pickup")]
    [DataRow("pickup-component", DisplayName = "a component pickup")]
    [DataRow("pickup-die", DisplayName = "a die pickup")]
    [DataRow("pickup-dunnage", DisplayName = "a dunnage pickup")]
    public void OnNavigatedTo_NonProductPickupWithPart_HidesLabelCard(string itemCode)
    {
        var labelService = new StubLabelService { Resolution = Finished() };
        var viewModel = CreateViewModel(labelService);

        viewModel.OnNavigatedTo(PickupState(
            RequestItemCatalog.FindById(itemCode),
            "PART-100",
            RequestJobPartAvailability.None with
            {
                JobPartNumber = "PART-100",
                CoilPartNumber = "PART-100",
                FlatstockPartNumber = "PART-100",
            }));

        Assert.IsFalse(viewModel.IsLabelCardVisible, $"`{itemCode}` moves material, not the finished product, so it carries no label card.");
        Assert.AreEqual(0, labelService.ResolveCount);
    }

    [TestMethod]
    public void OnNavigatedTo_UnavailableLabel_KeepsCardVisibleAndDisablesPrint()
    {
        var labelService = new StubLabelService
        {
            Resolution = new AigaLabelResolution
            {
                IsAvailable = false,
                UnavailableReason = AigaLabelUnavailableReason.NoWorkOrder,
                PartNumber = "PART-100",
            },
        };
        var viewModel = CreateViewModel(labelService);

        viewModel.OnNavigatedTo(PickupState(
            RequestItemCatalog.FindById("pickup-fg"),
            "PART-100",
            RequestJobPartAvailability.None with { JobPartNumber = "PART-100" }));

        Assert.IsTrue(viewModel.IsLabelCardVisible);
        Assert.IsFalse(viewModel.CanPrintLabel);
        Assert.AreNotEqual(string.Empty, viewModel.LabelStatusText);
    }

    [TestMethod]
    public void OnNavigatedTo_InProcessLabel_ShowsNextStepProjections()
    {
        var labelService = new StubLabelService
        {
            Resolution = InProcess("10", "29", "100-1823"),
        };
        var viewModel = CreateViewModel(labelService);

        viewModel.OnNavigatedTo(PickupState(
            RequestItemCatalog.FindById("pickup-fg"),
            "PART-100",
            RequestJobPartAvailability.None with { WorkOrder = "WO-055298", SequenceNumber = "10", JobPartNumber = "PART-100" }));

        Assert.AreEqual("WO-055298/1-0", viewModel.LabelWorkOrderText);
        Assert.AreEqual("10", viewModel.LabelOperationText);
        Assert.AreEqual("29", viewModel.LabelNextOperationText);
        Assert.AreEqual("100-1823", viewModel.LabelNextResourceText);
        Assert.IsTrue(viewModel.HasLabelNextOperation);
        Assert.IsTrue(viewModel.HasLabelNextResource);
        Assert.IsFalse(viewModel.ShowLabelStatusInfo);
        Assert.IsFalse(viewModel.ShowLabelStatusError);
    }

    [TestMethod]
    public void OnNavigatedTo_InProcessLabelWithoutNextStep_HidesNextProjections()
    {
        var labelService = new StubLabelService
        {
            Resolution = InProcess("29", string.Empty, string.Empty),
        };
        var viewModel = CreateViewModel(labelService);

        viewModel.OnNavigatedTo(PickupState(
            RequestItemCatalog.FindById("pickup-fg"),
            "PART-100",
            RequestJobPartAvailability.None with { WorkOrder = "WO-055298", SequenceNumber = "29", JobPartNumber = "PART-100" }));

        Assert.AreEqual("29", viewModel.LabelOperationText);
        Assert.IsFalse(viewModel.HasLabelNextOperation);
        Assert.IsFalse(viewModel.HasLabelNextResource);
    }

    [TestMethod]
    public async Task PrintLabelCommand_InvokesPromptWithResolvedLabel()
    {
        var labelService = new StubLabelService { Resolution = Finished() };
        var viewModel = CreateViewModel(labelService);
        viewModel.OnNavigatedTo(PickupState(
            RequestItemCatalog.FindById("pickup-fg"),
            "PART-100",
            RequestJobPartAvailability.None with { JobPartNumber = "PART-100" }));

        await viewModel.PrintLabelCommand.ExecuteAsync(null);

        Assert.AreEqual(1, labelService.PromptCount);
        Assert.IsNotNull(labelService.PromptedResolution);
        Assert.AreEqual(AigaLabelKind.FinishedPart, labelService.PromptedResolution!.Kind);
    }

    private static NewRequestSummaryViewModel CreateViewModel(IAigaLabelService labelService) =>
        new(
            new WaitlistTestNavigationService(),
            new RecordingRequestService(),
            new NoCoilService(),
            labelService: labelService);

    private static NewRequestFlowState PickupState(
        RequestItemDefinition? item,
        string inputValue,
        RequestJobPartAvailability? availability = null) => new()
        {
            WorkCenter = "100-07",
            Category = RequestCategory.Pickup,
            Item = item,
            InputValue = inputValue,
            Availability = availability ?? RequestJobPartAvailability.None,
            RequesterEmployeeNumber = "6229",
        };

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

    private static AigaLabelResolution InProcess(string sequence, string nextOperation, string nextResource) => new()
    {
        IsAvailable = true,
        Kind = AigaLabelKind.InProcessPart,
        PartNumber = "PART-100",
        WorkOrderType = "W",
        WorkOrderBaseId = "WO-055298",
        WorkOrderLotId = "1",
        WorkOrderSplitId = "0",
        WorkOrderSubId = "0",
        Sequence = sequence,
        NextOperation = nextOperation,
        NextResourceId = nextResource,
    };

    private sealed class StubLabelService : IAigaLabelService
    {
        public AigaLabelResolution? Resolution { get; init; }

        public AigaLabelContext? LastContext { get; private set; }

        public AigaLabelResolution? PromptedResolution { get; private set; }

        public int ResolveCount { get; private set; }

        public int PromptCount { get; private set; }

        public Task<AigaLabelResolution> ResolveAsync(
            AigaLabelContext context,
            CancellationToken cancellationToken = default)
        {
            ResolveCount++;
            LastContext = context;
            return Task.FromResult(Resolution ?? new AigaLabelResolution { IsAvailable = false, UnavailableReason = AigaLabelUnavailableReason.ReadFailed });
        }

        public Task<bool> ShowPrintPromptAsync(
            AigaLabelResolution resolution,
            CancellationToken cancellationToken = default)
        {
            PromptCount++;
            PromptedResolution = resolution;
            return Task.FromResult(true);
        }
    }

    private sealed class NoCoilService : ICoilAvailabilityService
    {
        public Task<WaitlistCoilInfo> GetCoilForJobAsync(string? workCenter, CancellationToken cancellationToken = default)
            => Task.FromResult(new WaitlistCoilInfo { HasCoil = false });
    }

    private sealed class RecordingRequestService : IWaitlistRequestService
    {
        public event EventHandler? RequestsChanged
        {
            add { }
            remove { }
        }

        public IReadOnlyList<WaitlistRequest> GetActiveRequests(string? building = null) => [];

        public WaitlistRequest? GetRequest(Guid requestId) => null;

        public IReadOnlyList<WaitlistRequest> GetMyRequests(string requesterEmployeeNumber, string? building = null) => [];

        public IReadOnlyList<WaitlistRequestAuditEntry> GetAuditTrail(Guid requestId) => [];

        public Task<IReadOnlyList<WaitlistRequestAuditEntry>> LoadAuditTrailAsync(Guid requestId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<WaitlistRequestAuditEntry>>([]);

        public void Reset()
        {
        }

        public Task<int> RefreshFromDatabaseAsync(string? building = null, CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task<WaitlistRequestSubmitResult> SubmitAsync(WaitlistRequestDraft draft, CancellationToken cancellationToken = default)
            => Task.FromResult(WaitlistRequestSubmitResult.Success(new WaitlistRequest()));

        public Task<bool> TransitionStatusAsync(Guid requestId, string status, string? cancellationReason = null, string? canceledByEmployeeNumber = null, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<WaitlistRequestCancelResult> CancelOwnRequestAsync(Guid requestId, string requesterEmployeeNumber, string? reason = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<WaitlistRequest?> UpdateNoteAsync(Guid requestId, string? note, string? actorEmployeeNumber = null, string? actorEmployeeName = null, CancellationToken cancellationToken = default)
            => Task.FromResult<WaitlistRequest?>(null);

        public Task<WaitlistRequest?> AcceptAsync(Guid requestId, string handlerEmployeeNumber, string? handlerEmployeeName = null, CancellationToken cancellationToken = default)
            => Task.FromResult<WaitlistRequest?>(null);

        public Task<WaitlistRequest?> CompleteAsync(Guid requestId, string handlerEmployeeNumber, string? handlerEmployeeName = null, CancellationToken cancellationToken = default)
            => Task.FromResult<WaitlistRequest?>(null);

        public Task<WaitlistRequest?> ReleaseAsync(Guid requestId, string handlerEmployeeNumber, string? handlerEmployeeName = null, CancellationToken cancellationToken = default)
            => Task.FromResult<WaitlistRequest?>(null);

        public Task<int> SetHandlerStatusAsync(Guid requestId, string? handlerStatus, string expectedMaterialHandler, CancellationToken cancellationToken = default)
            => Task.FromResult(0);
    }
}
