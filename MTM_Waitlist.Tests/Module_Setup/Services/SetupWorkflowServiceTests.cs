using System.Collections.Concurrent;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Waitlist.Services;
using MTM_Waitlist.Module_Core.Contracts.ViewModels;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.Services;
using MTM_Waitlist.Module_Setup.ViewModels;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_Setup.Services;

[TestClass]
public sealed class SetupWorkflowServiceTests
{
    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_SearchWorkOrderAsync_MultiplePartsMovesToPartSelection()
    {
        var service = CreateService();

        var result = await service.SearchWorkOrderAsync("WO-076951");

        Assert.IsTrue(result.Success);
        Assert.AreEqual(SetupWorkflowStep.PartSelection, service.State.CurrentStep);
        Assert.AreEqual("WO-076951", service.State.NormalizedWorkOrder);
        Assert.AreEqual(3, service.State.PartResults.Count);
    }

    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_SearchWorkOrderAsync_SinglePartMovesToSequenceSelection()
    {
        var service = CreateService();

        var result = await service.SearchWorkOrderAsync("WO-076952");

        Assert.IsTrue(result.Success);
        Assert.AreEqual(SetupWorkflowStep.SequenceSelection, service.State.CurrentStep);
        Assert.AreEqual(1, service.State.PartResults.Count);
        Assert.AreEqual(1, service.State.SequenceResults.Count);
    }

    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_SaveAsync_WhenActiveJobExistsRequestsReplacementConfirmation()
    {
        var service = CreateService();

        await service.SearchWorkOrderAsync("WO-076951");
        await service.SelectPartAsync("12345679");
        await service.SelectSequenceAsync("20");

        var result = await service.SaveAsync(false);

        Assert.IsFalse(result.Success);
        Assert.IsTrue(result.RequiresReplacementConfirmation);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Message));
    }

    // The dunnage type/part selection tests that previously ran against the retired sample catalog
    // (SetupDataCatalog) were removed together with the mock seam (FR-001/FR-014). Selecting a dunnage
    // type or part now reads the live receiving store, so that coverage moves to a live-database
    // integration test rather than being asserted against sample rows.

    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_SelectSequenceAsync_LoadsSubordinatePartsForReviewContext()
    {
        var service = CreateService();

        await service.SearchWorkOrderAsync("WO-076951");
        await service.SelectPartAsync("12345679");

        var sequenceResult = await service.SelectSequenceAsync("20");

        Assert.IsTrue(sequenceResult.Success);
        Assert.AreEqual(SetupWorkflowStep.DunnageTypeSelection, service.State.CurrentStep);
        Assert.IsTrue(service.State.SubordinateParts.Any(part => string.Equals(part.Category, "Coil", StringComparison.OrdinalIgnoreCase)));
        Assert.IsTrue(service.State.SubordinateParts.Any(part => string.Equals(part.Category, "Die", StringComparison.OrdinalIgnoreCase)));
        Assert.IsTrue(service.State.SubordinateParts.Any(part => string.Equals(part.Category, "Component", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_SelectSequenceAsync_KeepsSubordinatePartsWhoseLocationIsAPlantCode()
    {
        // Setup does not consult the ignored-locations set: that set keeps plant inventory codes out of the
        // waitlist's inventory location LISTS, and applying it here removed whole parts from the job.
        var service = CreateService();

        await service.SearchWorkOrderAsync("WO-076951");
        await service.SelectPartAsync("12345679");
        await service.SelectSequenceAsync("20");

        foreach (var plantCode in new[] { "WC", "NCM", "SHIP" })
        {
            Assert.IsTrue(
                service.State.SubordinateParts.Any(part =>
                    string.Equals(part.Location, plantCode, StringComparison.OrdinalIgnoreCase)),
                $"The subordinate part at '{plantCode}' is missing, so Setup is still filtering on ignored locations.");
        }
    }

    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_SelectSequenceAsync_KeepsTheJobsCoilAtItsWorkCentreLocation()
    {
        // The job's own coil, as WO-074171 has it: issued to the work centre, so Infor Visual reports its location
        // as 'WC'. Dropping it made the review, the saved record and the waitlist's coil availability all see a
        // job with no coil while Infor Visual carried one all along.
        var service = CreateService();

        await service.SearchWorkOrderAsync("WO-076951");
        await service.SelectPartAsync("12345679");
        await service.SelectSequenceAsync("20");

        var coil = service.State.SubordinateParts
            .SingleOrDefault(part => string.Equals(part.PartNumber, "MMC0000887", StringComparison.OrdinalIgnoreCase));

        Assert.IsNotNull(coil, "The job's coil is missing from the subordinate parts.");
        Assert.AreEqual("Coil", coil!.Category);
        Assert.AreEqual("WC", coil.Location, "The coil is at the work centre; its location is reported as it comes.");
    }

    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_ClearAllDunnageForPairAsync_RemovesAllAssignedItems()
    {
        var service = CreateService();

        await service.SearchWorkOrderAsync("WO-076951");
        await service.SelectPartAsync("12345679");
        await service.SelectSequenceAsync("20");
        await service.SelectDunnageTypeAsync("Coils");
        await service.SelectDunnagePartAsync("coil-a");
        await service.SelectDunnagePartAsync("coil-b");

        var clearResult = await service.ClearAllDunnageForPairAsync();

        Assert.IsTrue(clearResult.Success);
        Assert.AreEqual(0, service.State.SelectedDunnageParts.Count);
    }

    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_AddDunnageTypeAsync_WhenNameIsMissingReturnsValidationFailure()
    {
        var result = await CreateDunnageWorkflowService().AddDunnageTypeAsync(string.Empty);

        Assert.IsFalse(result.Success);
        Assert.IsTrue(result.Message.Contains("required", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_AddDunnagePartAsync_WhenTypeIdIsInvalidReturnsValidationFailure()
    {
        var result = await CreateDunnageWorkflowService().AddDunnagePartAsync("not-an-id", "Test Part");

        Assert.IsFalse(result.Success);
        Assert.IsTrue(result.Message.Contains("valid dunnage type", StringComparison.OrdinalIgnoreCase));
    }

    private static DunnageWorkflowService CreateDunnageWorkflowService() =>
        new(new MySqlHelperServer(), permissionService: new AlwaysPermittingPermissionService());

    /// <summary>
    /// A part linked to the selected part comes into the pair with it, and only one hop: a part linked to the
    /// linked part is not followed, and adding the same selected part again adds nothing twice.
    /// </summary>
    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_AddDunnagePartToPairAsync_AddsTheLinkedPartOneHopAndLeavesADuplicateAlone()
    {
        var source = Part("19", "Short Gaylords (>36 Inches)", "Short Gaylords", "Gaylords / Bulk Bins");
        var linked = Part("109", "40 x 48 Skids", "40 x 48 Skids", "Pallets / Skids");
        var secondHop = Part("200", "Corner Boards", "Corner Boards", "Pallets / Skids");
        var service = CreateService(
            new FakeDunnagePartLinkService(
            [
                new SetupDunnagePartLink { Id = 1, SourceDunnagePartId = 19, LinkedDunnagePartId = 109 },
                new SetupDunnagePartLink { Id = 2, SourceDunnagePartId = 109, LinkedDunnagePartId = 200 },
            ]),
            new FakeDunnageWorkflowService([source, linked, secondHop]));

        var result = await service.AddDunnagePartToPairAsync(source);
        var again = await service.AddDunnagePartToPairAsync(source);

        Assert.IsTrue(result.Success);
        Assert.IsTrue(again.Success);
        CollectionAssert.AreEqual(
            new[] { "19", "109" },
            service.State.SelectedDunnageParts.Select(part => part.Id).ToArray(),
            "The linked part joins the pair once, and the part linked to it is not followed.");
        StringAssert.Contains(result.Message, "40 x 48 Skids", "The message names the part added with the selected one.");
    }

    /// <summary>
    /// The link is one way: adding the linked part on its own does not bring the part that links to it with it.
    /// </summary>
    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_AddDunnagePartToPairAsync_DoesNotFollowTheLinkBackwards()
    {
        var source = Part("19", "Short Gaylords (>36 Inches)", "Short Gaylords", "Gaylords / Bulk Bins");
        var linked = Part("109", "40 x 48 Skids", "40 x 48 Skids", "Pallets / Skids");
        var service = CreateService(
            new FakeDunnagePartLinkService([new SetupDunnagePartLink { Id = 1, SourceDunnagePartId = 19, LinkedDunnagePartId = 109 }]),
            new FakeDunnageWorkflowService([source, linked]));

        var result = await service.AddDunnagePartToPairAsync(linked);

        Assert.IsTrue(result.Success);
        CollectionAssert.AreEqual(new[] { "109" }, service.State.SelectedDunnageParts.Select(part => part.Id).ToArray());
        Assert.AreEqual("Dunnage part '40 x 48 Skids' added to the job.", result.Message);
    }

    /// <summary>A linked-part read that fails must not stop the part the reader picked being added.</summary>
    [TestMethod]
    public async Task Service_SetupWorkflowServiceTests_AddDunnagePartToPairAsync_WhenTheLinkReadFailsStillAddsTheSelectedPart()
    {
        var source = Part("19", "Short Gaylords (>36 Inches)", "Short Gaylords", "Gaylords / Bulk Bins");
        var service = CreateService(
            new FakeDunnagePartLinkService(Array.Empty<SetupDunnagePartLink>(), new InvalidOperationException("store down")),
            new FakeDunnageWorkflowService([source]));

        var result = await service.AddDunnagePartToPairAsync(source);

        Assert.IsTrue(result.Success);
        CollectionAssert.AreEqual(new[] { "19" }, service.State.SelectedDunnageParts.Select(part => part.Id).ToArray());
        Assert.AreEqual("Dunnage part 'Short Gaylords (>36 Inches)' added to the job.", result.Message);
    }

    /// <summary>
    /// The pair list is bound to the screen, so the linked-part expansion must come back to the caller's context
    /// before it adds a linked part. Resuming on a worker thread ended the running application (0xC000027B) as
    /// soon as a dunnage part with a linked part was added.
    /// </summary>
    [TestMethod]
    public void Service_SetupWorkflowServiceTests_AddDunnagePartToPairAsync_ResumesOnTheCallersContextBeforeAddingALinkedPart()
    {
        var source = Part("19", "Short Gaylords (>36 Inches)", "Short Gaylords", "Gaylords / Bulk Bins");
        var linked = Part("109", "40 x 48 Skids", "40 x 48 Skids", "Pallets / Skids");
        var gate = new TaskCompletionSource<IReadOnlyList<SetupDunnagePartLink>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = CreateService(
            new GatedDunnagePartLinkService(gate.Task),
            new FakeDunnageWorkflowService([source, linked]));

        var callerThread = Environment.CurrentManagedThreadId;
        int? linkedAddedThread = null;
        service.State.SelectedDunnageParts.CollectionChanged += (_, args) =>
        {
            if (args.NewItems?.OfType<SetupDunnagePart>().Any(part => part.Id == "109") == true)
            {
                linkedAddedThread = Environment.CurrentManagedThreadId;
            }
        };

        var previous = SynchronizationContext.Current;
        var context = new QueueSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            var task = service.AddDunnagePartToPairAsync(source);

            gate.SetResult([new SetupDunnagePartLink { Id = 1, SourceDunnagePartId = 19, LinkedDunnagePartId = 109 }]);

            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!task.IsCompleted && DateTime.UtcNow < deadline)
            {
                if (!context.TryRunOne())
                {
                    Thread.Sleep(5);
                }
            }

            Assert.IsTrue(task.IsCompleted, "Adding the part completes once the caller's context is pumped.");
            var result = task.GetAwaiter().GetResult();
            Assert.IsTrue(result.Success);
            Assert.IsTrue(context.PostedCount > 0, "The link read posts its continuation back to the caller's context.");
            Assert.AreEqual(
                callerThread,
                linkedAddedThread,
                "The linked part is added on the caller's context, not on a worker thread.");
            CollectionAssert.AreEqual(new[] { "19", "109" }, service.State.SelectedDunnageParts.Select(part => part.Id).ToArray());
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private static SetupDunnagePart Part(string id, string waitlistName, string partNumber, string typeName) => new()
    {
        Id = id,
        PartNumber = partNumber,
        DisplayName = partNumber,
        WaitlistItem = true,
        WaitlistName = waitlistName,
        DunnageTypeName = typeName,
    };

    private static SetupWorkflowService CreateService(
        IDunnagePartLinkService? dunnagePartLinkService = null,
        IDunnageWorkflowService? dunnageWorkflowService = null)
    {
        var state = new SetupWorkflowState();

        // No mock toggle is seeded: internal stores are always live and the retired demo toggles no longer exist
        // (FR-003/FR-014). The Setup reads take no settings at all — the ignored-locations set is the waitlist's
        // inventory rule, and Setup no longer consults it.
        var mySqlHelperServer = new MySqlHelperServer();
        var workOrderValidationService = new WorkOrderValidationService();

        // The Setup lookups are served by the read-shape fallbacks, so the workflow tests inject fakes
        // backed by fixture data this test owns. The production sample catalog they used to share was
        // retired with the legacy mock system (FR-014, SC-013).
        var lookupService = new SetupLookupService(
            new FakeVisualReadFallback<VisualWorkOrderLookupRequest, VisualWorkOrderLookupRow>(
                request => SetupLookupFixtureData.GetParts(request.NormalizedWorkOrder)),
            new FakeVisualReadFallback<VisualOperationSequenceRequest, VisualOperationSequenceRow>(
                request => SetupLookupFixtureData.GetSequences(request.NormalizedWorkOrder, request.PartNumber)),
            new FakeVisualReadFallback<VisualSubordinatePartRequest, VisualSubordinatePartRow>(
                request => SetupLookupFixtureData.GetSubordinateParts(request.NormalizedWorkOrder, request.PartNumber, request.SequenceNumber)),
            new FakeVisualReadFallback<VisualWorkOrderSearchRequest, VisualWorkOrderSearchRow>(
                _ => Array.Empty<VisualWorkOrderSearchRow>()));
        var dunnageWorkflow = dunnageWorkflowService
            ?? new DunnageWorkflowService(mySqlHelperServer, permissionService: new AlwaysPermittingPermissionService());
        var activeJobCoordinatorService = new SetupActiveJobCoordinatorService();
        var persistenceService = new SetupPersistenceService(activeJobCoordinatorService, mySqlHelperServer);

        return new SetupWorkflowService(
            workOrderValidationService,
            lookupService,
            lookupService,
            dunnageWorkflow,
            persistenceService,
            state,
            new NoOpWorkOrderPartStockService(),
            dunnagePartLinkService ?? new NoOpDunnagePartLinkService());
    }

    /// <summary>The WIP-row stock read has its own test; these workflow tests need it to do nothing.</summary>
    private sealed class NoOpWorkOrderPartStockService : MTM_Waitlist.Module_Setup.Contracts.Services.ISetupWorkOrderPartStockService
    {
        public Task ApplyWorkOrderPartStockAsync(
            string normalizedWorkOrder,
            string partNumber,
            string sequenceNumber,
            IReadOnlyList<SetupSubordinatePart> subordinateParts,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    /// <summary>No configured links by default: the linked-parts tests hand in their own link list.</summary>
    private sealed class NoOpDunnagePartLinkService : IDunnagePartLinkService
    {
        public Task<IReadOnlyList<SetupDunnagePartLink>> GetLinksAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SetupDunnagePartLink>>(Array.Empty<SetupDunnagePartLink>());

        public Task<SetupSelectionResult> AddLinkAsync(int sourceDunnagePartId, int linkedDunnagePartId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> RemoveLinkAsync(int linkId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });
    }

    private sealed class FakeDunnagePartLinkService : IDunnagePartLinkService
    {
        private readonly IReadOnlyList<SetupDunnagePartLink> _links;
        private readonly Exception? _failure;

        public FakeDunnagePartLinkService(IReadOnlyList<SetupDunnagePartLink> links, Exception? failure = null)
        {
            _links = links;
            _failure = failure;
        }

        public Task<IReadOnlyList<SetupDunnagePartLink>> GetLinksAsync(CancellationToken cancellationToken = default) =>
            _failure is null
                ? Task.FromResult(_links)
                : Task.FromException<IReadOnlyList<SetupDunnagePartLink>>(_failure);

        public Task<SetupSelectionResult> AddLinkAsync(int sourceDunnagePartId, int linkedDunnagePartId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> RemoveLinkAsync(int linkId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });
    }

    /// <summary>A link read that completes only when the test lets it, so the continuation's thread can be watched.</summary>
    private sealed class GatedDunnagePartLinkService : IDunnagePartLinkService
    {
        private readonly Task<IReadOnlyList<SetupDunnagePartLink>> _links;

        public GatedDunnagePartLinkService(Task<IReadOnlyList<SetupDunnagePartLink>> links) => _links = links;

        public Task<IReadOnlyList<SetupDunnagePartLink>> GetLinksAsync(CancellationToken cancellationToken = default) => _links;

        public Task<SetupSelectionResult> AddLinkAsync(int sourceDunnagePartId, int linkedDunnagePartId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> RemoveLinkAsync(int linkId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });
    }

    /// <summary>A single-threaded synchronization context a test pumps by hand, standing in for the UI thread.</summary>
    private sealed class QueueSynchronizationContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _queue = new();

        public int PostedCount { get; private set; }

        public override void Post(SendOrPostCallback d, object? state)
        {
            PostedCount++;
            _queue.Enqueue((d, state));
        }

        public bool TryRunOne()
        {
            if (_queue.TryDequeue(out var item))
            {
                item.Callback(item.State);
                return true;
            }

            return false;
        }
    }

    /// <summary>A dunnage catalogue the test owns, so the linked-parts expansion is proved without a store read.</summary>
    private sealed class FakeDunnageWorkflowService : IDunnageWorkflowService
    {
        private readonly IReadOnlyList<SetupDunnagePart> _parts;

        public FakeDunnageWorkflowService(IReadOnlyList<SetupDunnagePart> parts) => _parts = parts;

        public Task<IReadOnlyList<SetupDunnageType>> GetDunnageTypesAsync(string partNumber, string sequenceNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SetupDunnageType>>(Array.Empty<SetupDunnageType>());

        public Task<IReadOnlyList<SetupDunnagePart>> GetDunnagePartsAsync(string dunnageTypeId, string partNumber, string sequenceNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SetupDunnagePart>>(Array.Empty<SetupDunnagePart>());

        public Task<IReadOnlyList<SetupDunnagePart>> GetAllDunnagePartsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_parts);

        public Task<SetupSelectionResult> AddDunnageTypeAsync(string typeName, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> AddDunnagePartAsync(string dunnageTypeId, string partName, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });
    }

    /// <summary>
    /// A permission service that admits everything, so a test about something else reaches the code beneath the
    /// gate. The gate itself is proved where it lives, in <c>SetupDunnageWorkflowServiceTests</c>.
    /// </summary>
    private sealed class AlwaysPermittingPermissionService : IPermissionService
    {
        public Task<bool> HasPermissionAsync(string permissionKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<IReadOnlyDictionary<string, bool>> HasPermissionsAsync(
            IEnumerable<string> permissionKeys,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<string, bool>>(
                permissionKeys.ToDictionary(key => key, _ => true, StringComparer.Ordinal));

        public void Invalidate()
        {
        }
    }

    private sealed class NoOpNavigationService : INavigationService
    {
        public event MTM_Waitlist.Module_Core.Contracts.Services.NavigationCompletedEventHandler? Navigated
        {
            add { }
            remove { }
        }

        public Microsoft.UI.Xaml.Controls.Frame? Frame
        {
            get => null;
            set { }
        }

        public bool CanGoBack => false;

        public bool GoBack() => false;

        public bool NavigateTo(string pageKey, object? parameter = null, bool clearNavigation = false) => true;

        public void SetListDataItemForNextConnectedAnimation(object item)
        {
        }
    }
}
