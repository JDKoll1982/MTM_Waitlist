using Microsoft.VisualStudio.TestTools.UnitTesting;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.Services;
using MTM_Waitlist.Module_Waitlist.ViewModels;

namespace MTM_Waitlist.Tests.Module_Waitlist.ViewModels;

/// <summary>
/// The submit-time job guard (026 MOD-001, FR-001 and FR-002), asserted through the confirm step's own command so
/// what is proven is what a person pressing Submit gets.
/// </summary>
/// <remarks>
/// <para>
/// <b>A refusal must mean something was compared.</b> The guard this replaces was handed the work center twice, so
/// it only ever compared a value with itself. Each test here changes exactly one side of the comparison and then
/// asks two things: did the submission happen, and did the operator get the message they already know.
/// </para>
/// <para>
/// <b>An unreadable store is not a refusal.</b> A read that throws, or that answers no job at all, must leave the
/// submission exactly as it was — allowed, with no new failure state — because refusing work the floor can raise
/// today is the regression this rule exists to prevent (FR-002).
/// </para>
/// </remarks>
[TestClass]
public sealed class NewRequestSummaryJobGuardTests
{
    private const string DraftJob = "WO-100";
    private const string OtherJob = "WO-200";

    [TestMethod]
    public async Task ViewModel_NewRequestSummaryJobGuardTests_AChangedJob_IsRefusedWithTheExistingMessage()
    {
        var requestService = new RecordingRequestService();
        var viewModel = BuildViewModel(requestService, new FixedJobProvider(OtherJob));

        viewModel.OnNavigatedTo(BuildState(DraftJob));
        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.AreEqual(0, requestService.SubmitCount, "A proven change must stop the submission, not warn after it.");
        Assert.AreEqual(NewRequestFlowRules.JobChangedMessage, viewModel.StatusMessage);
        Assert.IsTrue(viewModel.IsStatusError);
        Assert.IsTrue(viewModel.IsStatusVisible);
    }

    [TestMethod]
    public async Task ViewModel_NewRequestSummaryJobGuardTests_AnUnchangedJob_IsAccepted()
    {
        var requestService = new RecordingRequestService();
        var viewModel = BuildViewModel(requestService, new FixedJobProvider(DraftJob));

        viewModel.OnNavigatedTo(BuildState(DraftJob));
        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.AreEqual(1, requestService.SubmitCount, "The job is the one the draft was captured against.");
        Assert.AreNotEqual(NewRequestFlowRules.JobChangedMessage, viewModel.StatusMessage);
    }

    [TestMethod]
    public async Task ViewModel_NewRequestSummaryJobGuardTests_AJobThatDiffersOnlyByCase_IsAccepted()
    {
        var requestService = new RecordingRequestService();
        var viewModel = BuildViewModel(requestService, new FixedJobProvider(DraftJob.ToLowerInvariant()));

        viewModel.OnNavigatedTo(BuildState(DraftJob));
        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.AreEqual(1, requestService.SubmitCount, "The comparison is ordinal-ignore-case, so case is not a change.");
    }

    [TestMethod]
    public async Task ViewModel_NewRequestSummaryJobGuardTests_AProviderThatThrows_IsAcceptedWithNoNewFailureState()
    {
        var requestService = new RecordingRequestService();
        var viewModel = BuildViewModel(requestService, new ThrowingJobProvider());

        viewModel.OnNavigatedTo(BuildState(DraftJob));
        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.AreEqual(1, requestService.SubmitCount, "A read that failed proves nothing, so it cannot refuse work (FR-002).");
        Assert.AreNotEqual(NewRequestFlowRules.JobChangedMessage, viewModel.StatusMessage);
    }

    [TestMethod]
    public async Task ViewModel_NewRequestSummaryJobGuardTests_AProviderReturningNoJob_IsAccepted()
    {
        var requestService = new RecordingRequestService();
        var viewModel = BuildViewModel(requestService, new FixedJobProvider(string.Empty));

        viewModel.OnNavigatedTo(BuildState(DraftJob));
        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.AreEqual(1, requestService.SubmitCount, "No answer is not a change, so the submission continues (FR-002).");
        Assert.AreNotEqual(NewRequestFlowRules.JobChangedMessage, viewModel.StatusMessage);
    }

    [TestMethod]
    public async Task ViewModel_NewRequestSummaryJobGuardTests_ADraftWithNoJob_IsAcceptedEvenWhenTheWorkCenterHasOne()
    {
        // The draft captured no job, so there are not two known values to compare. A job-independent Item raised
        // against a work center that has since acquired a job is not a duplicate of anything.
        var requestService = new RecordingRequestService();
        var viewModel = BuildViewModel(requestService, new FixedJobProvider(OtherJob));

        viewModel.OnNavigatedTo(BuildState(string.Empty));
        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.AreEqual(1, requestService.SubmitCount, "Only two known, different jobs are a proven change (FR-001).");
    }

    [TestMethod]
    public async Task ViewModel_NewRequestSummaryJobGuardTests_AWorkCenterThatIsNotARealOne_IsRefusedBeforeTheSubmission()
    {
        // The guard below the job comparison is a shape check on the work center, and it has to be the shape check
        // rather than the job comparison wearing its name: handed the work center twice, the old call read the work
        // center AS the job id and refused with the job-changed sentence. The assertions below tell the two apart,
        // because the shape check answers in its own words while the job comparison answers in JobChangedMessage.
        var requestService = new RecordingRequestService();
        var viewModel = BuildViewModel(requestService, new FixedJobProvider(DraftJob));
        var state = BuildState(DraftJob);
        state.WorkCenter = "No active job";

        viewModel.OnNavigatedTo(state);
        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.AreEqual(0, requestService.SubmitCount, "A state with no real work center must not reach the store.");
        Assert.IsTrue(viewModel.IsStatusError);
        Assert.IsTrue(viewModel.IsStatusVisible);
        Assert.AreNotEqual(
            NewRequestFlowRules.JobChangedMessage,
            viewModel.StatusMessage,
            "A work center that is not a real one is not a changed job, so the job comparison must not be the rule that refuses.");
        Assert.AreEqual(
            NewRequestFlowRules.ValidateSelectedWorkCenter("No active job").Message,
            viewModel.StatusMessage,
            "The refusal must come from the work-center shape check.");
    }

    // ── Fixtures ────────────────────────────────────────────────────────────────────────────────────────────

    private static NewRequestSummaryViewModel BuildViewModel(
        IWaitlistRequestService requestService,
        IRequestJobPartAvailabilityProvider jobProvider) =>
        new(
            new WaitlistTestNavigationService(),
            requestService,
            new NoCoilAvailabilityService(),
            partPictureResolver: null,
            jobAvailabilityProvider: jobProvider);

    /// <summary>A state whose draft was captured against <paramref name="job"/>.</summary>
    private static NewRequestFlowState BuildState(string job) => new()
    {
        WorkCenter = "Expo Line 7",
        Category = RequestCategory.Deliver,
        Item = RequestItemCatalog.FindById("deliver-die"),
        Availability = RequestJobPartAvailability.All with { HasActiveJob = job.Length > 0, WorkOrder = job },
    };

    private sealed class FixedJobProvider(string workOrder) : IRequestJobPartAvailabilityProvider
    {
        public Task<RequestJobPartAvailability> GetAvailabilityAsync(string workCenter, CancellationToken cancellationToken = default) =>
            Task.FromResult(RequestJobPartAvailability.None with
            {
                HasActiveJob = workOrder.Length > 0,
                WorkOrder = workOrder,
            });
    }

    private sealed class ThrowingJobProvider : IRequestJobPartAvailabilityProvider
    {
        public Task<RequestJobPartAvailability> GetAvailabilityAsync(string workCenter, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The availability store could not be read.");
    }

    private sealed class NoCoilAvailabilityService : ICoilAvailabilityService
    {
        public Task<WaitlistCoilInfo> GetCoilForJobAsync(string? workCenter, CancellationToken cancellationToken = default) =>
            Task.FromResult(new WaitlistCoilInfo { HasCoil = false });
    }

    /// <summary>Counts submissions, so "refused" and "accepted" are told apart by what reached the store.</summary>
    private sealed class RecordingRequestService : IWaitlistRequestService
    {
        public int SubmitCount { get; private set; }

        public event EventHandler? RequestsChanged
        {
            add { }
            remove { }
        }

        public IReadOnlyList<WaitlistRequest> GetActiveRequests(string? building = null) => Array.Empty<WaitlistRequest>();

        public WaitlistRequest? GetRequest(Guid requestId) => null;

        public IReadOnlyList<WaitlistRequest> GetMyRequests(string requesterEmployeeNumber, string? building = null) =>
            Array.Empty<WaitlistRequest>();

        public IReadOnlyList<WaitlistRequestAuditEntry> GetAuditTrail(Guid requestId) =>
            Array.Empty<WaitlistRequestAuditEntry>();

        public Task<IReadOnlyList<WaitlistRequestAuditEntry>> LoadAuditTrailAsync(Guid requestId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<WaitlistRequestAuditEntry>>(Array.Empty<WaitlistRequestAuditEntry>());

        public void Reset()
        {
        }

        public Task<int> RefreshFromDatabaseAsync(string? building = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<WaitlistRequestSubmitResult> SubmitAsync(WaitlistRequestDraft draft, CancellationToken cancellationToken = default)
        {
            SubmitCount++;
            return Task.FromResult(WaitlistRequestSubmitResult.Success(new WaitlistRequest()));
        }

        public Task<bool> TransitionStatusAsync(
            Guid requestId,
            string status,
            string? cancellationReason = null,
            string? canceledByEmployeeNumber = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<WaitlistRequestCancelResult> CancelOwnRequestAsync(
            Guid requestId,
            string requesterEmployeeNumber,
            string? reason = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<WaitlistRequest?> UpdateNoteAsync(
            Guid requestId,
            string? note,
            string? actorEmployeeNumber = null,
            string? actorEmployeeName = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<WaitlistRequest?>(null);

        public Task<WaitlistRequest?> AcceptAsync(
            Guid requestId,
            string handlerEmployeeNumber,
            string? handlerEmployeeName = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<WaitlistRequest?>(null);

        public Task<WaitlistRequest?> CompleteAsync(
            Guid requestId,
            string handlerEmployeeNumber,
            string? handlerEmployeeName = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<WaitlistRequest?>(null);

        public Task<WaitlistRequest?> ReleaseAsync(
            Guid requestId,
            string handlerEmployeeNumber,
            string? handlerEmployeeName = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<WaitlistRequest?>(null);

        public Task<int> SetHandlerStatusAsync(
            Guid requestId,
            string? handlerStatus,
            string expectedMaterialHandler,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }
}
