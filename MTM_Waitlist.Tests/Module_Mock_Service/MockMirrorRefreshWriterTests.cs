using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Mock.Services;
using MTM_Waitlist.Mock.Service.Contracts;
using MTM_Waitlist.Mock.Service.Services;

namespace MTM_Waitlist.Tests.Module_Mock_Service;

/// <summary>
/// The row count the writer reports for a payload, proven without a database: the count is what the
/// refresh record states alongside the snapshot (FR-013), and it must agree with what the procedure
/// loads for every shape JSON can hold.
/// </summary>
[TestClass]
public sealed class MockMirrorRefreshWriterTests
{
    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_CountPayloadRows_AnEmptyArrayReportsNoRows()
    {
        Assert.AreEqual(0, MockMirrorRefreshWriter.CountPayloadRows("[]"));
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_CountPayloadRows_EachTopLevelObjectIsOneRow()
    {
        const string payload = """[{"part_number":"A"},{"part_number":"B"}]""";

        Assert.AreEqual(2, MockMirrorRefreshWriter.CountPayloadRows(payload));
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_CountPayloadRows_APayloadThatIsNotAnArrayReportsNoRows()
    {
        Assert.AreEqual(0, MockMirrorRefreshWriter.CountPayloadRows("""{"part_number":"A"}"""));
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_CountPayloadRows_APayloadTooShortToHoldAnArrayReportsNoRows()
    {
        Assert.AreEqual(0, MockMirrorRefreshWriter.CountPayloadRows("["));
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_CountPayloadRows_WhitespaceAroundTheArrayIsIgnored()
    {
        const string payload = """
              [ {"part_number":"A"} ]
            """;

        Assert.AreEqual(1, MockMirrorRefreshWriter.CountPayloadRows(payload));
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_CountPayloadRows_BracketsInsideAStringValueDoNotChangeTheCount()
    {
        const string payload = """[{"note":"[x]"},{"note":"{y}"}]""";

        Assert.AreEqual(2, MockMirrorRefreshWriter.CountPayloadRows(payload));
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_CountPayloadRows_AnEscapedQuoteDoesNotEndTheString()
    {
        const string payload = """[{"note":"a\"b]c"}]""";

        Assert.AreEqual(1, MockMirrorRefreshWriter.CountPayloadRows(payload));
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_CountPayloadRows_AClosingBracketInsideAStringDoesNotEndTheArray()
    {
        const string payload = """[{"note":"not ] yet"},{"note":"still here"}]""";

        Assert.AreEqual(2, MockMirrorRefreshWriter.CountPayloadRows(payload));
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_CountPayloadRows_AnArrayValueNestedInARowCountsTheRowOnce()
    {
        const string payload = """[{"dies":["D1","D2"]},{"dies":[]}]""";

        Assert.AreEqual(2, MockMirrorRefreshWriter.CountPayloadRows(payload));
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_RefreshAsync_WithoutAConfiguredConnectionRefusesBeforeContactingTheStore()
    {
        var writer = new MockMirrorRefreshWriter(string.Empty);

        Assert.ThrowsExactly<InvalidOperationException>(
            () => writer.RefreshAsync(AnyShape(), "[]").GetAwaiter().GetResult());
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_RefreshAsync_WithoutAShapeThrows()
    {
        var writer = new MockMirrorRefreshWriter("Server=unused;");

        Assert.ThrowsExactly<ArgumentNullException>(
            () => writer.RefreshAsync(null!, "[]").GetAwaiter().GetResult());
    }

    [TestMethod]
    public void Service_MockMirrorRefreshWriterTests_RefreshAsync_WithoutAPayloadThrows()
    {
        var writer = new MockMirrorRefreshWriter("Server=unused;");

        Assert.ThrowsExactly<ArgumentNullException>(
            () => writer.RefreshAsync(AnyShape(), null!).GetAwaiter().GetResult());
    }

    private static VisualReadShape AnyShape() =>
        VisualReadShapeCatalog.Create().First();
}
