using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Shared.Services;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.Services;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// Builds the two-column completion answer a test wants from one flat result: the rows the floor supplied go right,
/// everything else goes left, and a failed read is failed on both sides.
/// </summary>
/// <remarks>
/// A test that only cares what the step does with a given set of cards can write that set once. A test that needs one
/// column to fail while the other answers builds <see cref="GenericRequestPartCompletions"/> itself.
/// </remarks>
internal static class GenericRequestPartCompletionsTest
{
    public static GenericRequestPartCompletions From(
        GenericRequestStepResult<GenericRequestPartOption> result)
    {
        if (result.Presentation == GenericRequestPresentation.Unavailable)
        {
            return new GenericRequestPartCompletions(result, result);
        }

        return new GenericRequestPartCompletions(
            Split(result, part => part.Source != SequenceSource.WipFloor),
            Split(result, part => part.Source == SequenceSource.WipFloor));
    }

    private static GenericRequestStepResult<GenericRequestPartOption> Split(
        GenericRequestStepResult<GenericRequestPartOption> result,
        Func<GenericRequestPartOption, bool> belongs) =>
        result.Items.Where(belongs).ToArray() is { Length: > 0 } rows
            ? GenericRequestStepResult<GenericRequestPartOption>.Populated(rows, result.AttemptedAtUtc)
            : GenericRequestStepResult<GenericRequestPartOption>.Empty(result.AttemptedAtUtc);
}

/// <summary>
/// The answers a generic request step talks to, held in memory, so a test can say what a store would answer without
/// a database.
/// </summary>
/// <remarks>
/// Every read is a settable result rather than a fixed value: what a step does with an unavailable read, an empty one
/// and a populated one is the behaviour under test, and a double that could only answer "populated" could not show it.
/// </remarks>
internal sealed class StubGenericRequestStepData : IGenericRequestStepData
{
    public GenericRequestStepResult<GenericRequestWorkCenterOption> WorkCenters { get; set; } =
        GenericRequestStepResult<GenericRequestWorkCenterOption>.Empty(DateTimeOffset.UtcNow);

    public GenericRequestStepResult<GenericRequestCategoryOption> Categories { get; set; } =
        GenericRequestStepResult<GenericRequestCategoryOption>.Empty(DateTimeOffset.UtcNow);

    public GenericRequestStepResult<GenericRequestItemOption> Items { get; set; } =
        GenericRequestStepResult<GenericRequestItemOption>.Empty(DateTimeOffset.UtcNow);

    /// <summary>What the scrap step's own read answers.</summary>
    public GenericRequestStepResult<GenericRequestScrapOption> ScrapTypes { get; set; } =
        GenericRequestStepResult<GenericRequestScrapOption>.Unavailable(DateTimeOffset.UtcNow);

    /// <summary>What the die step's own read answers, so a search can populate, find nothing, or fail.</summary>
    public GenericRequestStepResult<GenericRequestDieOption> Dies { get; set; } =
        GenericRequestStepResult<GenericRequestDieOption>.Unavailable(DateTimeOffset.UtcNow);

    /// <summary>What the die step's fuzzy part read answers before an exact part is chosen.</summary>
    public GenericRequestStepResult<GenericRequestDiePartOption> DieParts { get; set; } =
        GenericRequestStepResult<GenericRequestDiePartOption>.Empty(DateTimeOffset.UtcNow);

    /// <summary>The terms the die step searched with, in the order it searched.</summary>
    public List<string> DieSearches { get; } = new();

    /// <summary>The terms the die step's fuzzy part search read with, in the order it read.</summary>
    public List<string> DiePartSearches { get; } = new();

    public GenericRequestStepAvailability Availability { get; set; } =
        GenericRequestStepAvailability.Ready(DateTimeOffset.UtcNow);

    /// <summary>What the queue answers, and what it is told, when a draft is submitted.</summary>
    public Func<GenericRequestDraft, GenericRequestSubmission> SubmitResult { get; set; } =
        draft => GenericRequestSubmission.Raised("ba1d2c3e-0000-4000-8000-000000000001", DateTimeOffset.UtcNow);

    public GenericRequestDraft? SubmittedDraft { get; private set; }

    public int SubmitCount { get; private set; }

    public Task<GenericRequestStepResult<GenericRequestWorkCenterOption>> ReadWorkCentersAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(WorkCenters);

    public Task<GenericRequestStepResult<GenericRequestCategoryOption>> ReadCategoriesAsync(string workCenter, CancellationToken cancellationToken = default) =>
        Task.FromResult(Categories);

    public Task<GenericRequestStepResult<GenericRequestItemOption>> ReadItemsAsync(string category, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items);

    public Task<GenericRequestStepResult<GenericRequestScrapOption>> ReadScrapTypesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(ScrapTypes);

    public Task<GenericRequestStepResult<GenericRequestDieOption>> ReadDiesAsync(string searchText, CancellationToken cancellationToken = default)
    {
        DieSearches.Add(searchText);
        return Task.FromResult(Dies);
    }

    public Task<GenericRequestStepResult<GenericRequestDiePartOption>> ReadDiePartsAsync(
        string searchText,
        CancellationToken cancellationToken = default)
    {
        DiePartSearches.Add(searchText);
        return Task.FromResult(DieParts);
    }

    public Task<GenericRequestStepAvailability> ReadStepAvailabilityAsync(GenericRequestStep step, CancellationToken cancellationToken = default) =>
        Task.FromResult(Availability);

    public Task<GenericRequestSubmission> SubmitAsync(GenericRequestDraft draft, CancellationToken cancellationToken = default)
    {
        SubmitCount++;
        SubmittedDraft = draft;
        return Task.FromResult(SubmitResult(draft));
    }
}

/// <summary>
/// The flow's own navigation, recorded rather than followed, so a test can see which step a step asked for.
/// </summary>
internal sealed class StubGenericRequestNavigator : IGenericRequestNavigator
{
    public GenericRequestDraft Draft { get; } = new();

    public GenericRequestStep CurrentStep { get; private set; } = GenericRequestStep.WorkCenter;

    public List<GenericRequestStep> Visited { get; } = new();

    /// <summary>How many times the flow was asked to start over, so a test can prove the button did it once.</summary>
    public int StartAnotherCount { get; private set; }

    /// <summary>How many times the flow was asked to show the waitlist.</summary>
    public int LeaveToWaitlistCount { get; private set; }


    public void GoTo(GenericRequestStep step)
    {
        CurrentStep = step;
        Visited.Add(step);
    }

    public void GoBack(GenericRequestStep step)
    {
        CurrentStep = step;
        Visited.Add(step);
    }

    public void LeaveToWaitlist() => LeaveToWaitlistCount++;

    public void StartAnother() => StartAnotherCount++;
}

/// <summary>
/// The plant's dunnage catalogue, held in memory, so a test can say what the receiving store would answer.
/// </summary>
/// <remarks>
/// Three shapes, because they are the three the flows must tell apart: parts in hand, a read that succeeded and
/// found none, and a read that failed. <see cref="Failure"/> is what makes the third, and
/// <see cref="ReadCount"/> lets a test prove the catalogue was read once rather than per surface.
/// </remarks>
internal sealed class FakeDunnageCatalogueReader : IDunnageCatalogueReader
{
    public IReadOnlyList<DunnageCataloguePart> Parts { get; set; } = Array.Empty<DunnageCataloguePart>();

    public Exception? Failure { get; set; }

    public int ReadCount { get; private set; }

    public Task<IReadOnlyList<DunnageCataloguePart>> ReadAllAsync(CancellationToken cancellationToken = default)
    {
        ReadCount++;

        return Failure is null
            ? Task.FromResult(Parts)
            : Task.FromException<IReadOnlyList<DunnageCataloguePart>>(Failure);
    }
}

/// <summary>One dunnage part as the catalogue holds it, for the doubles below to return.</summary>
internal static class FakeDunnageCataloguePart
{
    public static DunnageCataloguePart Of(
        string partNumber,
        string typeName = "Rack",
        string imagePath = "",
        string waitlistName = "") =>
        new()
        {
            Id = $"ID-{partNumber}",
            TypeId = "TYPE-1",
            PartNumber = partNumber,
            DisplayName = partNumber,
            WaitlistItem = true,
            WaitlistName = string.IsNullOrWhiteSpace(waitlistName) ? partNumber : waitlistName,
            DunnageTypeName = typeName,
            HomeLocation = "ROW-1",
            ImagePath = imagePath,
        };
}

/// <summary>The work-center catalog, reduced to the one member the raise path reads.</summary>
internal sealed class StubWorkCenterCatalogService : IWorkCenterCatalogService
{
    public string ComputerName { get; set; } = "WCTEST";

    public string GetCurrentComputerName() => ComputerName;

    public Task<IReadOnlyList<ComputerOption>> GetAvailableComputersAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ComputerOption>>(Array.Empty<ComputerOption>());

    public Task<WorkCenterCatalogResult> GetCatalogAsync(string workstationName, CancellationToken cancellationToken = default) =>
        Task.FromResult(new WorkCenterCatalogResult());

    public Task<IReadOnlyList<string>> GetHotWorkCenterNamesAsync(string workstationName, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

    public Task<string?> SaveHotWorkCentersAsync(
        string workstationName,
        IReadOnlyCollection<string> hotWorkCenters,
        CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
}

/// <summary>The item picker, reduced to the reads the generic flow makes.</summary>
internal sealed class StubNewRequestPickerService : INewRequestPickerService
{
    /// <summary>The definitions the picker holds for every category, unless a test says otherwise.</summary>
    public IReadOnlyList<RequestItemDefinition> Items { get; set; } = Array.Empty<RequestItemDefinition>();

    /// <summary>
    /// Whether the picker answers only the category it was asked about, which is what the live picker does. A test
    /// that reads one category while a card on it is answered by another category's row needs this to be true.
    /// </summary>
    public bool HonourCategory { get; set; }

    public IReadOnlyList<RequestCategory> GetCategoriesInOrder() => Array.Empty<RequestCategory>();

    public IReadOnlyList<RequestItemDefinition> GetItems(RequestCategory category) =>
        HonourCategory ? Items.Where(item => item.Category == category).ToArray() : Items;

    public IReadOnlyList<RequestItemDefinition> GetVisibleItems(RequestCategory category, RequestJobPartAvailability availability) =>
        Array.Empty<RequestItemDefinition>();

    public IReadOnlyList<RequestCategory> GetVisibleCategories(RequestJobPartAvailability availability) =>
        Array.Empty<RequestCategory>();

    public IReadOnlyList<RequestItemDefinition> GetAllVisible(RequestJobPartAvailability availability) =>
        Array.Empty<RequestItemDefinition>();
}

/// <summary>The item configuration, reduced to a read that returns nothing configured.</summary>
internal sealed class StubRequestItemConfigurationService : IRequestItemConfigurationService
{
    /// <summary>The rows the store holds, unless a test says otherwise.</summary>
    public RequestItemConfigurationSet Configurations { get; set; } =
        RequestItemConfigurationSet.From(Array.Empty<RequestItemConfiguration>());

    public Task<RequestItemConfigurationSet> GetConfigurationsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Configurations);

    public Task<RequestItemConfiguration> GetConfigurationAsync(string itemCode, CancellationToken cancellationToken = default) =>
        Task.FromResult(new RequestItemConfiguration { Item = itemCode });
}

/// <summary>
/// The plant's part-classification codes, held in memory. The shipped rows answer by default, which is the same
/// answer a store holding the seed gives; a test that needs a code the seed does not carry adds it.
/// </summary>
internal sealed class StubPartClassificationProvider : IPartClassificationProvider
{
    public StubPartClassificationProvider(PartClassificationMap? map = null) => Current = map ?? PartClassificationMap.BuiltIn;

    public PartClassificationMap Current { get; private set; }

    /// <summary>How many times a read was asked for, which is what proves a step reads the codes once.</summary>
    public int RefreshCount { get; private set; }

    /// <summary>Whether the read fails, as a store that cannot be asked would.</summary>
    public bool RefreshFails { get; set; }

    public Task<PartClassificationMap> RefreshAsync(CancellationToken cancellationToken = default)
    {
        RefreshCount++;

        if (RefreshFails)
        {
            throw new InvalidOperationException("The classification store could not be asked.");
        }

        return Task.FromResult(Current);
    }

    /// <summary>Replaces the mapping in force, as a completed read would.</summary>
    public void Set(PartClassificationMap map) => Current = map;
}

/// <summary>The part data seam, answering nothing, so a test never reaches a plant system.</summary>
internal sealed class StubGenericRequestPartData : IGenericRequestPartData
{
    public Task<GenericRequestPartCompletions> ReadCompletionsAsync(
        string searchText,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(GenericRequestPartCompletionsTest.From(
            GenericRequestStepResult<GenericRequestPartOption>.Unavailable(DateTimeOffset.UtcNow)));

    public Task<GenericRequestQuantityReading> ReadQuantityAsync(
        string partNumber,
        string sequence,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow));

    public Task<GenericRequestQuantityReading> ReadPartQuantityAsync(
        string partNumber,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(GenericRequestQuantityReading.Unavailable(DateTimeOffset.UtcNow));
}

/// <summary>The live die search, as a test configures it, without an Infor Visual connection.</summary>
internal sealed class StubGenericRequestDieData : IGenericRequestDieData
{
    public GenericRequestStepResult<GenericRequestDieOption> Dies { get; set; } =
        GenericRequestStepResult<GenericRequestDieOption>.Unavailable(DateTimeOffset.UtcNow);

    public GenericRequestStepResult<GenericRequestDiePartOption> Parts { get; set; } =
        GenericRequestStepResult<GenericRequestDiePartOption>.Empty(DateTimeOffset.UtcNow);

    public Task<GenericRequestStepResult<GenericRequestDieOption>> ReadDiesAsync(
        string searchText,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Dies);

    public Task<GenericRequestStepResult<GenericRequestDiePartOption>> ReadPartsAsync(
        string searchText,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Parts);
}

/// <summary>
/// The job running at a work center, held in memory, so a test can say what the offer would be told without a
/// database or the Setup module.
/// </summary>
/// <remarks>
/// The probe and the read answer separately, because they are asked at two different moments: the probe names the job
/// so the requester can be offered it, and the values are read only once they accept (FR-001, FR-002). The counts are
/// what lets a test prove nothing was read before the choice.
/// </remarks>
internal sealed class StubGenericRequestJobFillData : IGenericRequestJobFillData
{
    /// <summary>The running job's work order, or null when no job is running.</summary>
    public string? RunningJobWorkOrder { get; set; }

    /// <summary>The values an accepted offer reads, or null when the job went away before the read.</summary>
    public GenericRequestJobFill? Fill { get; set; }

    /// <summary>Whether the probe could not answer.</summary>
    public bool ProbeFails { get; set; }

    /// <summary>Whether the value read could not answer.</summary>
    public bool ReadFails { get; set; }

    /// <summary>The time the failing value read reports, so a test can prove it is drawn.</summary>
    public DateTimeOffset ReadAttemptedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public int ProbeCount { get; private set; }

    public int ReadCount { get; private set; }

    public Task<GenericRequestStepResult<GenericRequestJobFillCandidate>> ProbeAsync(
        string workCenter,
        CancellationToken cancellationToken = default)
    {
        ProbeCount++;

        if (ProbeFails)
        {
            return Task.FromResult(GenericRequestStepResult<GenericRequestJobFillCandidate>.Unavailable(ReadAttemptedAtUtc));
        }

        return Task.FromResult(
            string.IsNullOrWhiteSpace(RunningJobWorkOrder)
                ? GenericRequestStepResult<GenericRequestJobFillCandidate>.Empty(ReadAttemptedAtUtc)
                : GenericRequestStepResult<GenericRequestJobFillCandidate>.Populated(
                    (MTM_Waitlist.GenericRequest.Models.GenericRequestJobFillCandidate[])[new GenericRequestJobFillCandidate { WorkOrder = RunningJobWorkOrder! }],
                    ReadAttemptedAtUtc));
    }

    public Task<GenericRequestStepResult<GenericRequestJobFill>> ReadAsync(
        string workCenter,
        CancellationToken cancellationToken = default)
    {
        ReadCount++;

        if (ReadFails)
        {
            return Task.FromResult(GenericRequestStepResult<GenericRequestJobFill>.Unavailable(ReadAttemptedAtUtc));
        }

        return Task.FromResult(
            Fill is null
                ? GenericRequestStepResult<GenericRequestJobFill>.Empty(ReadAttemptedAtUtc)
                : GenericRequestStepResult<GenericRequestJobFill>.Populated((MTM_Waitlist.GenericRequest.Models.GenericRequestJobFill[])[Fill], ReadAttemptedAtUtc));
    }
}

/// <summary>The signed-in person, as a session would report them.</summary>
internal sealed class StubPersonIdentity : IPersonIdentity
{
    public long UserId { get; set; } = 7;

    public string SignInName { get; set; } = "JKOLL";

    public string DisplayName { get; set; } = "J. Koll";

    public string? EmployeeNumber { get; set; } = "1234";

    public string CurrentRoleCode { get; set; } = "MATERIAL_HANDLER";

    public IReadOnlyList<string> HeldRoleCodes { get; set; } = (string[])["MATERIAL_HANDLER"];

    public bool IsSignedIn { get; set; } = true;

    public bool Holds(string roleCode) => HeldRoleCodes.Contains(roleCode, StringComparer.OrdinalIgnoreCase);
}

/// <summary>The account records, answering one active person for the signed-in employee number.</summary>
internal sealed class StubEmployeeDirectoryService : IEmployeeDirectoryService
{
    public EmployeeIdentity? Found { get; set; }

    public Task<EmployeeIdentity?> FindByEmployeeIdentifierAsync(
        string employeeIdentifier,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Found);
}

/// <summary>The arrangement, held in memory, answering the snapshot both cards resolve against.</summary>
/// <remarks>
/// A snapshot is built from ordinary assignment rows, so a test states the luggers, their statuses and their order
/// exactly as the store would return them, and can say that the read failed by handing over the empty snapshot the
/// service itself answers on an outage.
/// </remarks>
internal sealed class FakeLuggerArrangementService : ILuggerArrangementService
{
    public LuggerArrangementSnapshot Snapshot { get; set; } = LuggerArrangementSnapshot.Empty;

    public int SnapshotReadCount { get; private set; }

    public Task<LuggerArrangementSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        SnapshotReadCount++;
        return Task.FromResult(Snapshot);
    }

    public Task<IReadOnlyList<Lugger>> GetLuggersAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Lugger>>(Array.Empty<Lugger>());

    public Task<IReadOnlyList<ScrapAssignment>> GetAssignmentsAsync(
        string scrapTypeKey,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ScrapAssignment>>(Array.Empty<ScrapAssignment>());

    public Task<long> GetChangeWatermarkAsync(CancellationToken cancellationToken = default) => Task.FromResult(0L);

    public Task<IReadOnlyList<ArrangementChange>> GetChangesAfterAsync(
        long afterId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ArrangementChange>>(Array.Empty<ArrangementChange>());

    public Task<int> AddLuggerAsync(
        string luggerName,
        int displayPosition,
        string actorEmployeeNumber,
        string actorEmployeeName,
        CancellationToken cancellationToken = default) => Task.FromResult(1);

    public Task<int> RenameLuggerAsync(
        string luggerPublicId,
        string luggerName,
        string actorEmployeeNumber,
        string actorEmployeeName,
        CancellationToken cancellationToken = default) => Task.FromResult(1);

    public Task<int> SetLuggerPositionAsync(
        string luggerPublicId,
        int displayPosition,
        string actorEmployeeNumber,
        string actorEmployeeName,
        CancellationToken cancellationToken = default) => Task.FromResult(1);

    public Task<int> RemoveLuggerAsync(
        string luggerPublicId,
        string actorEmployeeNumber,
        string actorEmployeeName,
        CancellationToken cancellationToken = default) => Task.FromResult(1);

    public Task<int> SetStatusAsync(
        string luggerPublicId,
        string status,
        string? reason,
        string actorEmployeeNumber,
        string actorEmployeeName,
        CancellationToken cancellationToken = default) => Task.FromResult(1);

    public Task<int> PromoteLuggerAsync(
        string luggerPublicId,
        string scrapTypeKey,
        string actorEmployeeNumber,
        string actorEmployeeName,
        CancellationToken cancellationToken = default) => Task.FromResult(1);

    public Task<int> AssignScrapTypeAsync(
        string scrapType,
        string luggerPublicId,
        int sortPosition,
        string actorEmployeeNumber,
        string actorEmployeeName,
        CancellationToken cancellationToken = default) => Task.FromResult(1);

    public Task<int> UnassignScrapTypeAsync(
        string scrapTypeKey,
        string luggerPublicId,
        string actorEmployeeNumber,
        string actorEmployeeName,
        CancellationToken cancellationToken = default) => Task.FromResult(1);
}

/// <summary>One arrangement row, as the arrangement read returns it, for the fakes above to return.</summary>
internal static class FakeScrapAssignment
{
    public static ScrapAssignment Of(
        string scrapType,
        string luggerName,
        string luggerStatus = LuggerStatus.Available,
        bool isDumpPoint = true,
        int sortPosition = 1,
        int displayPosition = 1) =>
        new()
        {
            LuggerPublicId = $"LUG-{luggerName}",
            LuggerName = luggerName,
            LuggerStatus = luggerStatus,
            LuggerDisplayPosition = displayPosition,
            ScrapType = scrapType,
            ScrapTypeKey = scrapType.Trim().ToLowerInvariant(),
            IsDumpPoint = isDumpPoint,
            SortPosition = sortPosition,
        };
}

/// <summary>The queue's write door, recording every request it is handed.</summary>
/// <remarks>
/// It records what the flow asks to raise rather than what the queue's own draft looks like, because that is the seam
/// the flow now knows (024-dependency-modernization, MOD-007). Where the mapping onto the draft matters, a test uses the
/// real submitter over the in-memory queue instead.
/// </remarks>
internal sealed class RecordingGenericRequestSubmitter : IGenericRequestSubmitter
{
    public List<GenericRequestSubmitRequest> Submitted { get; } = new();

    /// <summary>
    /// What the queue answers, when a test needs something other than "raised". The default raises the request, so a
    /// test that says nothing about the outcome still gets the ordinary one.
    /// </summary>
    public Func<GenericRequestSubmitRequest, GenericRequestSubmitResult>? SubmitResult { get; set; }

    /// <summary>When set, every raise throws it, standing in for a queue that cannot be reached.</summary>
    public Exception? SubmitFailure { get; set; }

    public Task<GenericRequestSubmitResult> SubmitAsync(
        GenericRequestSubmitRequest request,
        CancellationToken cancellationToken = default)
    {
        Submitted.Add(request);

        if (SubmitFailure is not null)
        {
            throw SubmitFailure;
        }

        return Task.FromResult(
            SubmitResult is not null ? SubmitResult(request) : GenericRequestSubmitResult.Raised(Guid.NewGuid()));
    }
}
