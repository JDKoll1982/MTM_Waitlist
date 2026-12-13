using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.Services;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Waitlist.Services;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// What a raised generic die request records, and that several chosen dies raise several requests
/// (020-generic-wc-die-search FR-011, FR-012).
/// </summary>
/// <remarks>
/// The request's one value column holds one die, so several dies can never be folded into one entry: each chosen die
/// is its own request, and each carries the die's own answer so its card can name the die and where it lives.
/// </remarks>
[TestClass]
public sealed class GenericRequestDieSubmissionTests
{
    [TestMethod]
    public async Task Service_GenericRequestDieSubmissionTests_SubmitAsync_ThreeChosenDiesRaiseThreeRequests()
    {
        var requests = new RecordingGenericRequestSubmitter();
        var data = CreateLive(requests);

        var result = await data.SubmitAsync(DieDraft(
            Die("FGT0602-01", "U-B0-01"),
            Die("FGT0602-02", "U-B0-02"),
            Die("FGT0603-01", "U-B1-01")));

        Assert.IsTrue(result.IsRaised, result.FailureMessage);
        Assert.AreEqual(3, result.RaisedCount, "one request per chosen die (FR-011).");
        Assert.AreEqual(3, requests.Submitted.Count);
        CollectionAssert.AreEqual(
            new[] { "FGT0602-01", "FGT0602-02", "FGT0603-01" },
            requests.Submitted.Select(draft => draft.InputValue).ToArray(),
            "each request's own value is the die it is for, which is what keeps them apart on the queue");
    }

    [TestMethod]
    public async Task Service_GenericRequestDieSubmissionTests_SubmitAsync_EachRequestRecordsItsOwnDieAndLocation()
    {
        var requests = new RecordingGenericRequestSubmitter();
        var data = CreateLive(requests);

        await data.SubmitAsync(DieDraft(Die("FGT0602-01", "U-B0-01"), Die("FGT0602-02", "U-B0-02")));

        var first = GenericRequestDieAnswer.TryRead(requests.Submitted[0].Answers);
        var second = GenericRequestDieAnswer.TryRead(requests.Submitted[1].Answers);

        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
        Assert.AreEqual("FGT0602-01", first!.DieNumber);
        Assert.AreEqual("U-B0-01", first.DieLocation);
        Assert.AreEqual("FGT0602-02", second!.DieNumber, "each request names its own die, not the first one (FR-012).");
        Assert.AreEqual("U-B0-02", second.DieLocation);
    }

    [TestMethod]
    public async Task Service_GenericRequestDieSubmissionTests_SubmitAsync_ADieWithNoLocationRecordsNoLocationKey()
    {
        var requests = new RecordingGenericRequestSubmitter();
        var data = CreateLive(requests);

        await data.SubmitAsync(DieDraft(Die("FGT0602-01", string.Empty)));

        var recorded = requests.Submitted[0].Answers;

        Assert.IsNotNull(recorded);
        Assert.IsTrue(recorded!.ContainsKey(GenericRequestDieAnswer.DieNumberKey));
        Assert.IsFalse(
            recorded.ContainsKey(GenericRequestDieAnswer.DieLocationKey),
            "an unknown location is stored as no answer, so the card can tell absent from empty (FR-006).");
    }

    [TestMethod]
    public async Task Service_GenericRequestDieSubmissionTests_SubmitAsync_OneChosenDieStillRaisesOneRequest()
    {
        var requests = new RecordingGenericRequestSubmitter();
        var data = CreateLive(requests);

        var result = await data.SubmitAsync(DieDraft(Die("FGT0602-01", "U-B0-01")));

        Assert.AreEqual(1, result.RaisedCount, "the ordinary single-request path is unchanged (FR-011).");
        Assert.AreEqual(1, requests.Submitted.Count);
    }

    /// <summary>
    /// A write that fails part-way through the chosen dies stops the batch and says how much of it landed, rather
    /// than reporting a whole batch that only partly did (FR-019).
    /// </summary>
    [TestMethod]
    public async Task Service_GenericRequestDieSubmissionTests_SubmitAsync_ASecondDieThatFailsStopsTheBatchAndSaysHowManyWereRaised()
    {
        var raises = 0;
        var requests = new RecordingGenericRequestSubmitter
        {
            SubmitResult = _ => ++raises == 1
                ? GenericRequestSubmitResult.Raised(Guid.NewGuid())
                : GenericRequestSubmitResult.PersistenceFailure("the second row was refused"),
        };

        var result = await CreateLive(requests).SubmitAsync(
            DieDraft(Die("FGT0602-01", "U-B0-01"), Die("FGT0602-02", "U-B0-02")));

        Assert.IsFalse(result.IsRaised, "a batch that partly landed is not a raised request.");
        StringAssert.Contains(
            result.FailureMessage,
            "1 of 2 requests were raised before it failed",
            "the failure states how much of the batch landed (FR-019).");
        Assert.AreEqual(2, requests.Submitted.Count, "the walk stops at the failure rather than carrying on over it.");
    }

    private static GenericRequestDieOption Die(string number, string location) =>
        new(number, "DIE", location);

    private static GenericRequestDraft DieDraft(params GenericRequestDieOption[] dies)
    {
        var draft = new GenericRequestDraft
        {
            WorkCenter = "WC-1",
            Building = "B-1",
            Category = "Pickup",
            ItemCode = "pickup-die",
            ItemName = "Die",
            RequiresDie = true,
        };

        draft.SelectedDies.AddRange(dies);
        draft.DieNumber = dies.Length == 0 ? string.Empty : dies[0].DieNumber;

        return draft;
    }

    private static GenericRequestLiveStepData CreateLive(IGenericRequestSubmitter requests) =>
        new(
            new StubWorkCenterCatalogService(),
            new StubNewRequestPickerService(),
            new StubRequestItemConfigurationService(),
            requests,
            new StubPersonIdentity(),
            new StubEmployeeDirectoryService
            {
                Found = new EmployeeIdentity { EmployeeNumber = "1234", DisplayName = "J. Koll", IsActive = true },
            },
            new StubGenericRequestDieData(),
            new FakeDunnageCatalogueReader(),
            new FakeLuggerArrangementService());
}
