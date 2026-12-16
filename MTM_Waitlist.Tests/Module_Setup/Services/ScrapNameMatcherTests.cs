using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.Services;

namespace MTM_Waitlist.Tests.Module_Setup.Services;

[TestClass]
public sealed class ScrapNameMatcherTests
{
    private static readonly string[] s_scrapTypes =
    [
        "Scrap Type Required",
        "No Scrap",
        "3003 Aluminum",
        "5052 aluminum",
        "Galvanized Steel",
        "Steel",
        "Skeleton",
        "Gaylord",
    ];

    [TestMethod]
    public void Service_ScrapNameMatcherTests_User8ScrapValue_NamesThePickerType()
    {
        var part = new SetupSubordinatePart
        {
            PartNumber = "MMF0006003",
            Description = "Coil",
            SequenceNumber = "10",
            User8 = "Scrap = Skeleton",
        };

        var match = ScrapNameMatcher.Match([part], s_scrapTypes).Single();

        Assert.AreEqual("Skeleton", match.ScrapType);
        Assert.AreEqual("Skeleton", match.MatchedText);
        Assert.AreEqual(SetupScrapNameSource.User8, match.Source);
        Assert.AreEqual("Scrap = Skeleton", match.SourceText, "The basis shows the field's own text.");
        Assert.AreEqual("MMF0006003", match.PartNumber);
        Assert.AreEqual("10", match.SequenceNumber);
    }

    [TestMethod]
    public void Service_ScrapNameMatcherTests_User8Galvanized_FindsGalvanizedSteelThroughTheAlias()
    {
        var part = new SetupSubordinatePart { PartNumber = "MMF0005507", User8 = "Scrap = Galvanized", SequenceNumber = "10" };

        var match = ScrapNameMatcher.Match([part], s_scrapTypes).Single();

        Assert.AreEqual("Galvanized Steel", match.ScrapType);
        Assert.AreEqual("Galvanized", match.MatchedText);
    }

    [TestMethod]
    public void Service_ScrapNameMatcherTests_User10Description_NamesThePickerType()
    {
        var part = new SetupSubordinatePart { PartNumber = "MMF0005507", User10 = "Aluminum 5052-H32", SequenceNumber = "10" };

        var match = ScrapNameMatcher.Match([part], s_scrapTypes).Single();

        Assert.AreEqual("5052 aluminum", match.ScrapType);
        Assert.AreEqual(SetupScrapNameSource.User10, match.Source);
    }

    [TestMethod]
    public void Service_ScrapNameMatcherTests_User10MaterialDescription_FindsTheSteelTypeThroughTheAlias()
    {
        var part = new SetupSubordinatePart { PartNumber = "MMF0005507", User10 = "Hot Rolled P&O HSLA-F Grade 50 per ASTM A1011" };

        var match = ScrapNameMatcher.Match([part], s_scrapTypes).Single();

        Assert.AreEqual("Steel", match.ScrapType);
    }

    [TestMethod]
    public void Service_ScrapNameMatcherTests_LubricantInUser8_IsNotReadAsAScrapName()
    {
        var part = new SetupSubordinatePart { PartNumber = "MMF0005507", User8 = "Renoform OS 7802", SequenceNumber = "10" };

        Assert.AreEqual(0, ScrapNameMatcher.Match([part], s_scrapTypes).Count);
    }

    [TestMethod]
    public void Service_ScrapNameMatcherTests_DecisionWords_AreNeverMatched()
    {
        var part = new SetupSubordinatePart { PartNumber = "P-1", User8 = "Scrap = No Scrap" };

        Assert.AreEqual(0, ScrapNameMatcher.Match([part], s_scrapTypes).Count);
    }

    [TestMethod]
    public void Service_ScrapNameMatcherTests_User8AlterGaylord_NamesGaylord()
    {
        var part = new SetupSubordinatePart { PartNumber = "MMF0006010", User8 = "Scrap = Alter Gaylord" };

        var match = ScrapNameMatcher.Match([part], s_scrapTypes).Single();

        Assert.AreEqual("Gaylord", match.ScrapType);
    }

    [TestMethod]
    public void Service_ScrapNameMatcherTests_CustomPickerType_IsMatched()
    {
        var part = new SetupSubordinatePart { PartNumber = "P-2", User8 = "Scrap = Brass" };

        var match = ScrapNameMatcher.Match([part], ["Scrap Type Required", "No Scrap", "Brass"]).Single();

        Assert.AreEqual("Brass", match.ScrapType);
    }

    [TestMethod]
    public void Service_ScrapNameMatcherTests_SamePartOnTwoSequences_IsListedOncePerScrapType()
    {
        var parts = new[]
        {
            new SetupSubordinatePart { PartNumber = "MMF0005507", SequenceNumber = "10", User8 = "Scrap = Skeleton" },
            new SetupSubordinatePart { PartNumber = "MMF0005507", SequenceNumber = "20", User8 = "Scrap = Skeleton" },
        };

        Assert.AreEqual(1, ScrapNameMatcher.Match(parts, s_scrapTypes).Count);
    }
}
