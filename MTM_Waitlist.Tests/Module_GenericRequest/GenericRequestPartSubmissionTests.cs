using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.GenericRequest.Services;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Waitlist.Services;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// What a raised generic part request records on itself, and that two different parts at one work center are two
/// requests rather than one request refused as a duplicate.
/// </summary>
[TestClass]
public sealed class GenericRequestPartSubmissionTests
{
    [TestMethod]
    public async Task Service_GenericRequestPartSubmissionTests_SubmitAsync_APartRequestRecordsThePartNumberAsItsValue()
    {
        var requests = new RecordingGenericRequestSubmitter();
        var data = CreateLive(requests);

        var result = await data.SubmitAsync(PartDraft("100-AAA"));

        Assert.IsTrue(result.IsRaised, result.FailureMessage);
        Assert.AreEqual(
            "100-AAA",
            requests.Submitted[0].InputValue,
            "The part number is what the request is about, so the queue can tell one part request from another.");
    }

    [TestMethod]
    public async Task Service_GenericRequestPartSubmissionTests_SubmitAsync_TwoDifferentPartsAtTheSameWorkCenterAreNotDuplicates()
    {
        var queue = new WaitlistRequestService();
        var data = CreateLive(new GenericRequestSubmitter(queue));

        var first = await data.SubmitAsync(PartDraft("100-AAA"));
        var second = await data.SubmitAsync(PartDraft("200-BBB"));

        Assert.IsTrue(first.IsRaised, first.FailureMessage);
        Assert.IsTrue(
            second.IsRaised,
            $"People can request more than one part from a work center. The queue said: {second.FailureMessage}");
        Assert.AreEqual(2, queue.GetActiveRequests().Count, "both parts reached the queue as their own requests");
    }

    [TestMethod]
    public async Task Service_GenericRequestPartSubmissionTests_SubmitAsync_TheSamePartAtTheSameWorkCenterIsStillADuplicate()
    {
        var queue = new WaitlistRequestService();
        var data = CreateLive(new GenericRequestSubmitter(queue));

        var first = await data.SubmitAsync(PartDraft("100-AAA"));
        var second = await data.SubmitAsync(PartDraft("100-AAA"));

        Assert.IsTrue(first.IsRaised, first.FailureMessage);
        Assert.IsTrue(second.IsDuplicate, "the same part at the same work center is still refused as a duplicate");
        Assert.AreEqual(1, queue.GetActiveRequests().Count);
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

    private static GenericRequestDraft PartDraft(string partNumber) =>
        new()
        {
            Building = "Expo Drive",
            WorkCenter = "WC-1",
            Category = "Pickup",
            ItemCode = "pickup-component",
            ItemName = "Part",
            PartNumber = partNumber,
            PartDescription = "Bracket",
            PartType = RequestPartType.StampedPart,
            RequiresPart = true,
        };
}
