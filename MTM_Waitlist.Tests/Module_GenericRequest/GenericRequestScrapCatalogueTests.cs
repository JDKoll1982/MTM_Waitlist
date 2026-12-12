using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.Module_Core.Services;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The picture and the description each shipped scrap type draws on the scrap step.
/// </summary>
/// <remarks>
/// The catalogue is presentation only: the plant's list of types is <see cref="ScrapTypeCatalog"/>, and a type that
/// list gains later must still reach the picker. What is pinned here is that every shipped type is described, and
/// that a type nobody described keeps its name rather than disappearing.
/// </remarks>
[TestClass]
public sealed class GenericRequestScrapCatalogueTests
{
    [TestMethod]
    public void Unit_GenericRequestScrapCatalogueTests_EveryShippedScrapTypeCarriesADescriptionAndAPicture()
    {
        foreach (var scrapType in ScrapTypeCatalog.All)
        {
            var presentation = GenericRequestScrapCatalogue.For(scrapType);

            Assert.AreNotEqual(
                string.Empty,
                presentation.DescriptionKey,
                $"'{scrapType}' is a type the plant ships, so its card must say what it is");
            StringAssert.StartsWith(
                presentation.IllustrationPath,
                "ms-appx:///Assets/Scrap/",
                $"'{scrapType}' must draw the packaged illustration that belongs to it");
        }
    }

    [TestMethod]
    public void Unit_GenericRequestScrapCatalogueTests_TheTypeNameIsMatchedWithoutRegardToCaseOrSurroundingSpaces()
    {
        var lower = GenericRequestScrapCatalogue.For("  5052 ALUMINUM ");
        var exact = GenericRequestScrapCatalogue.For("5052 aluminum");

        Assert.AreEqual(exact.IllustrationPath, lower.IllustrationPath, "a stored type reaches the arrangement in whatever case Visual recorded it");
        Assert.AreEqual(exact.DescriptionKey, lower.DescriptionKey);
    }

    [TestMethod]
    public void Unit_GenericRequestScrapCatalogueTests_ATypeTheCatalogueDoesNotDescribeIsLeftWithItsNameAlone()
    {
        var presentation = GenericRequestScrapCatalogue.For("Aardvark Scrap");

        Assert.AreEqual(string.Empty, presentation.DescriptionKey, "an undescribed type draws no description rather than someone else's");
        Assert.AreEqual(string.Empty, presentation.IllustrationPath, "and no picture rather than another type's");
        Assert.AreEqual(string.Empty, GenericRequestScrapCatalogue.For(string.Empty).IllustrationPath, "and a blank type is not looked up at all");
    }

    [TestMethod]
    public void Unit_GenericRequestScrapCatalogueTests_ACardDrawsWhatItsOptionSays()
    {
        var option = new GenericRequestScrapOption("Galvanized Steel");

        StringAssert.Contains(option.IllustrationPath, "galvanized-steel", "the option hands the card its own type's picture");
        Assert.AreNotEqual(string.Empty, option.Description, "and its own type's description");
    }
}
