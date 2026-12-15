using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Shared.Models;

namespace MTM_Waitlist.Tests.Module_Shared.Models;

/// <summary>
/// The shared catalogue row's display text: it resolves to the waitlist name the receiving store keeps, trimmed,
/// and falls back only when the data is blank.
/// </summary>
[TestClass]
public sealed class DunnageCataloguePartTests
{
    [TestMethod]
    public void Model_DunnageCataloguePartTests_WaitlistDisplayNameUsesTheTrimmedWaitlistName()
    {
        var part = new DunnageCataloguePart
        {
            PartNumber = "DNG0007788",
            DisplayName = "Rack, 24 x 36 wire",
            WaitlistItem = true,
            WaitlistName = "  Wire Rack  ",
        };

        Assert.AreEqual("Wire Rack", part.WaitlistName);
        Assert.AreEqual("Wire Rack", part.WaitlistDisplayName);
    }

    [TestMethod]
    public void Model_DunnageCataloguePartTests_WaitlistDisplayNameFallsBackWhenTheWaitlistNameIsBlank()
    {
        Assert.AreEqual(
            "Rack, 24 x 36 wire",
            new DunnageCataloguePart { PartNumber = "DNG0007788", DisplayName = "Rack, 24 x 36 wire" }.WaitlistDisplayName,
            "A blank waitlist name falls back to the part's own display name.");

        Assert.AreEqual(
            "DNG0007788",
            new DunnageCataloguePart { PartNumber = "DNG0007788" }.WaitlistDisplayName,
            "When every name is blank the part number keeps the card from being empty.");
    }
}
