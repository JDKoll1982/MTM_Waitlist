using System.Diagnostics;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.Services;

namespace MTM_Waitlist.Tests.Module_Waitlist.Services;

/// <summary>
/// The store-side half of the duplicate rule (FR-003, FR-004, FR-005): a request raised on one workstation is
/// refused when the same work is already active on another, and the store can never be the reason a person cannot
/// submit.
/// </summary>
/// <remarks>
/// <para>
/// The fast path and the store path are told apart by which of them answered. A duplicate this session already
/// holds is refused with no read at all; a duplicate only the store knows about is refused after one, and the
/// answer names the stored row rather than anything this service remembered.
/// </para>
/// <para>
/// "Unreadable" is exercised in both shapes the real seam can take: an exception thrown at the caller, and a read
/// that never answers. Both must end in an accepted submission, which is the whole of FR-005.
/// </para>
/// </remarks>
[TestClass]
public sealed class WaitlistRequestDuplicateSubmitTests
{
    [TestMethod]
    public async Task Service_WaitlistRequestDuplicateSubmitTests_SubmitAsync_RefusesADuplicateRaisedOnAnotherWorkstation()
    {
        var stored = StoreRow(Guid.Parse("f0000000-00aa-4000-8000-00000000ac01"));
        var helper = new DuplicateReadStub(DuplicateAnswer.OneRow(stored));
        var service = new WaitlistRequestService(helper);

        var result = await service.SubmitAsync(CreateDraft());

        Assert.AreEqual(
            WaitlistRequestSubmitStatus.DuplicateWarningRequired,
            result.Status,
            "A duplicate on another workstation must be refused, and it is not something this session has loaded.");
        Assert.AreEqual(
            Guid.Parse("f0000000-00aa-4000-8000-00000000ac01"),
            result.Request!.Id,
            "The refusal names the active request the store answered, so the operator can see what holds the place.");
        Assert.IsFalse(
            helper.Calls.Any(call => call == "insert"),
            "A refused submission must not reach the insert.");
        Assert.AreEqual(0, service.GetActiveRequests("Expo Drive").Count, "Nothing may be added to the session.");
    }

    [TestMethod]
    public async Task Service_WaitlistRequestDuplicateSubmitTests_SubmitAsync_ReadsTheStoreBeforeInserting_AndAsksForTheDraftsFourValues()
    {
        var helper = new DuplicateReadStub(DuplicateAnswer.NoRows());
        var service = new WaitlistRequestService(helper);

        await service.SubmitAsync(CreateDraft());

        var readIndex = helper.Calls.IndexOf(WaitlistRequestService.ActiveMatchProcedure);
        var insertIndex = helper.Calls.IndexOf("insert");

        Assert.IsTrue(readIndex >= 0, "The submit path must ask the store before inserting (FR-003).");
        Assert.IsTrue(
            readIndex < insertIndex,
            $"The duplicate read has to come before the insert, or the row is already written when it answers. Calls: {string.Join(", ", helper.Calls)}");
        Assert.AreEqual(WaitlistRequestService.ActiveMatchProcedure, helper.LastQueryProcedure);

        var parameters = helper.LastQueryParameters!;
        Assert.AreEqual("Expo Drive", parameters["p_building"]);
        Assert.AreEqual("Press 12", parameters["p_work_center"]);
        Assert.AreEqual("deliver-wrong-coil", parameters["p_item"]);
        Assert.AreEqual("Wrong material at press", parameters["p_input_value"]);
    }

    [TestMethod]
    public async Task Service_WaitlistRequestDuplicateSubmitTests_SubmitAsync_AsksForABlankInputValueAsNull()
    {
        // A draft with no detail is stored as NULL, and the procedure compares NULL-safely, so asking for an empty
        // string would never match the very row this check exists to find.
        var helper = new DuplicateReadStub(DuplicateAnswer.NoRows());
        var service = new WaitlistRequestService(helper);
        var draft = new WaitlistRequestDraft
        {
            Building = "Expo Drive",
            WorkCenter = "Press 12",
            Category = "Deliver",
            Item = "deliver-wrong-coil",
            InputValue = "   ",
            ActiveSetupJobId = "JOB-1001",
            WorkCenterName = "Press 12",
            RequesterEmployeeNumber = "6229",
            RequesterEmployeeName = "John Koll",
        };

        await service.SubmitAsync(draft);

        Assert.AreEqual(WaitlistRequestService.ActiveMatchProcedure, helper.LastQueryProcedure);
        Assert.IsNull(helper.LastQueryParameters!["p_input_value"], "a blank answer has to be asked for as NULL");
    }

    [TestMethod]
    public async Task Service_WaitlistRequestDuplicateSubmitTests_SubmitAsync_AcceptsWhenTheStoreAnswersNoActiveMatch()
    {
        var helper = new DuplicateReadStub(DuplicateAnswer.NoRows());
        var service = new WaitlistRequestService(helper);

        var result = await service.SubmitAsync(CreateDraft());

        Assert.AreEqual(WaitlistRequestSubmitStatus.Success, result.Status);
        Assert.IsTrue(
            helper.Calls.Any(call => call == WaitlistRequestService.ActiveMatchProcedure),
            "The acceptance has to have come from a read that answered no match, not from a read that never happened.");
        Assert.IsTrue(helper.Calls.Any(call => call == "insert"), "With no active match the request must be raised.");
        Assert.AreEqual(1, service.GetActiveRequests("Expo Drive").Count);
    }

    [TestMethod]
    public async Task Service_WaitlistRequestDuplicateSubmitTests_SubmitAsync_AcceptsWhenTheDuplicateReadThrows()
    {
        var helper = new DuplicateReadStub(DuplicateAnswer.Fails(new InvalidOperationException("the store did not answer")));
        var service = new WaitlistRequestService(helper);

        var result = await service.SubmitAsync(CreateDraft());

        Assert.AreEqual(WaitlistRequestSubmitStatus.Success, result.Status, "A failed duplicate read must not block (FR-005).");
        Assert.AreEqual(
            "Request submitted.",
            result.Message,
            "No new failure state may be shown for a read that failed; the person sees the ordinary success.");
        Assert.IsTrue(helper.Calls.Any(call => call == "insert"));
        Assert.AreEqual(1, service.GetActiveRequests("Expo Drive").Count);
    }

    [TestMethod]
    public async Task Service_WaitlistRequestDuplicateSubmitTests_SubmitAsync_AcceptsWhenTheDuplicateReadOutlivesItsTimeout()
    {
        var helper = new DuplicateReadStub(DuplicateAnswer.ThatNeverAnswers());
        var service = new WaitlistRequestService(helper);
        var stopwatch = Stopwatch.StartNew();

        var result = await service.SubmitAsync(CreateDraft());

        stopwatch.Stop();

        Assert.AreEqual(WaitlistRequestSubmitStatus.Success, result.Status, "A read that never answers must not block (FR-005).");
        Assert.IsTrue(
            stopwatch.Elapsed >= WaitlistRequestService.DuplicateReadTimeout * 0.8,
            $"The submission returned after {stopwatch.Elapsed.TotalSeconds:0.0}s, so something other than the timeout ended the read.");
        Assert.IsTrue(
            stopwatch.Elapsed < WaitlistRequestService.DuplicateReadTimeout + TimeSpan.FromSeconds(5),
            $"The submission waited {stopwatch.Elapsed.TotalSeconds:0.0}s, so the read was not bounded by its "
            + $"{WaitlistRequestService.DuplicateReadTimeout.TotalSeconds:0}s timeout.");
        Assert.IsTrue(helper.Calls.Any(call => call == "insert"), "Once the read is given up on, the insert still happens.");
    }

    [TestMethod]
    public async Task Service_WaitlistRequestDuplicateSubmitTests_SubmitAsync_ACancellationFromTheCallerIsNotReadAsNoMatch()
    {
        // Giving up on a slow store is FR-005. A person who cancelled the submit is a different thing entirely, and
        // the submission must stop rather than be raised behind their back.
        var helper = new DuplicateReadStub(DuplicateAnswer.ThatNeverAnswers());
        var service = new WaitlistRequestService(helper);
        using var cancellation = new CancellationTokenSource();
        var submit = service.SubmitAsync(CreateDraft(), cancellation.Token);

        cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAsync<OperationCanceledException>(() => submit);
        Assert.IsFalse(helper.Calls.Any(call => call == "insert"), "A cancelled submit must not write anything.");
    }

    [TestMethod]
    public async Task Service_WaitlistRequestDuplicateSubmitTests_SubmitAsync_RefusesAKnownDuplicateBeforeTheStoreIsAsked()
    {
        // The fast path is the in-memory check, and it must answer first: a duplicate this workstation already
        // knows about must cost no round trip at all (FR-004).
        var helper = new DuplicateReadStub(DuplicateAnswer.NoRows());
        var service = new WaitlistRequestService(helper);
        var draft = CreateDraft();

        var first = await service.SubmitAsync(draft);
        helper.Calls.Clear();

        var refused = await service.SubmitAsync(draft);

        Assert.AreEqual(WaitlistRequestSubmitStatus.Success, first.Status);
        Assert.AreEqual(WaitlistRequestSubmitStatus.DuplicateWarningRequired, refused.Status);
        Assert.AreEqual(first.Request!.Id, refused.Request!.Id, "The in-memory row is what the refusal names.");
        Assert.IsFalse(
            helper.Calls.Any(call => call == WaitlistRequestService.ActiveMatchProcedure),
            "The fast path must answer before the store is asked (FR-004).");
        Assert.AreEqual(1, service.GetActiveRequests("Expo Drive").Count);
    }

    private static Dictionary<string, object?> StoreRow(Guid publicId) => new(StringComparer.OrdinalIgnoreCase)
    {
        ["public_id"] = publicId.ToString(),
        ["building"] = "Expo Drive",
        ["work_center"] = "Press 12",
        ["category"] = "Deliver",
        ["item"] = "deliver-wrong-coil",
        ["input_value"] = "Wrong material at press",
        ["active_setup_job_id"] = "JOB-1001",
        ["work_center_name"] = "Press 12",
        ["requester_employee_number"] = "6229",
        ["requester_employee_name"] = "John Koll",
        ["status"] = "Pending",
        ["requested_utc"] = new DateTime(2026, 12, 5, 14, 0, 0, DateTimeKind.Unspecified),
        ["is_overdue"] = 0,
    };

    private static WaitlistRequestDraft CreateDraft() => new()
    {
        Building = "Expo Drive",
        WorkCenter = "Press 12",
        Category = "Deliver",
        Item = "deliver-wrong-coil",
        InputValue = "Wrong material at press",
        ActiveSetupJobId = "JOB-1001",
        WorkCenterName = "Press 12",
        RequesterEmployeeNumber = "6229",
        RequesterEmployeeName = "John Koll",
        TargetTimeUtc = DateTimeOffset.UtcNow.AddMinutes(15),
        IsOverdue = false,
        AssignedMaterialHandler = "M. Lewis",
    };

    /// <summary>What the harness's store answers for the duplicate read.</summary>
    private sealed class DuplicateAnswer
    {
        private DuplicateAnswer(
            IReadOnlyList<Dictionary<string, object?>>? rows,
            Exception? failure,
            bool neverAnswers)
        {
            Rows = rows;
            Failure = failure;
            NeverAnswers = neverAnswers;
        }

        public IReadOnlyList<Dictionary<string, object?>>? Rows { get; }

        public Exception? Failure { get; }

        public bool NeverAnswers { get; }

        public static DuplicateAnswer NoRows() => new(Array.Empty<Dictionary<string, object?>>(), null, false);

        public static DuplicateAnswer OneRow(Dictionary<string, object?> row) =>
            new(new[] { row }, null, false);

        public static DuplicateAnswer Fails(Exception failure) => new(null, failure, false);

        public static DuplicateAnswer ThatNeverAnswers() => new(null, null, true);
    }

    /// <summary>
    /// The store as far as the submit path is concerned: one duplicate read, then the insert and the audit write.
    /// </summary>
    private sealed class DuplicateReadStub : IMySqlHelperServer
    {
        private readonly DuplicateAnswer _answer;

        public DuplicateReadStub(DuplicateAnswer answer) => _answer = answer;

        /// <summary>Every call, in order, so a test can say what came first.</summary>
        public List<string> Calls { get; } = new();

        public string? LastQueryProcedure { get; private set; }

        public IReadOnlyDictionary<string, object?>? LastQueryParameters { get; private set; }

        public async Task<IReadOnlyList<Dictionary<string, object?>>> ExecuteStoredProcedureQueryAsync(
            string storedProcedureName,
            IReadOnlyDictionary<string, object?> parameters,
            MySqlDatabaseTarget databaseTarget,
            CancellationToken cancellationToken = default)
        {
            Calls.Add(storedProcedureName);
            LastQueryProcedure = storedProcedureName;
            LastQueryParameters = parameters;

            if (_answer.NeverAnswers)
            {
                // A read that never answers, which only the caller's own timeout can end.
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            }

            if (_answer.Failure is not null)
            {
                throw _answer.Failure;
            }

            return _answer.Rows ?? Array.Empty<Dictionary<string, object?>>();
        }

        public Task<int> ExecuteStoredProcedureNonQueryAsync(
            string storedProcedureName,
            IReadOnlyDictionary<string, object?> parameters,
            MySqlDatabaseTarget databaseTarget,
            CancellationToken cancellationToken = default)
        {
            Calls.Add("insert");
            return Task.FromResult(1);
        }
    }
}
