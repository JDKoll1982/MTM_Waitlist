using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Waitlist.Models;

namespace MTM_Waitlist.Tests.Module_Waitlist.Models;

/// <summary>
/// The glyph a Category card draws is a scan aid: each of the four categories draws its own, so no two cards look
/// alike.
/// </summary>
[TestClass]
public sealed class NewRequestCategoryGlyphsTests
{
    [TestMethod]
    public void Model_NewRequestCategoryGlyphsTests_EachCategoryDrawsItsOwnGlyph()
    {
        Assert.AreEqual(NewRequestCategoryGlyphs.Goods, NewRequestCategoryGlyphs.For(RequestCategory.Pickup));
        Assert.AreEqual(NewRequestCategoryGlyphs.Send, NewRequestCategoryGlyphs.For(RequestCategory.Deliver));
        Assert.AreEqual(NewRequestCategoryGlyphs.Help, NewRequestCategoryGlyphs.For(RequestCategory.Assist));
        Assert.AreEqual(NewRequestCategoryGlyphs.Written, NewRequestCategoryGlyphs.For(RequestCategory.Other));
    }

    [TestMethod]
    public void Model_NewRequestCategoryGlyphsTests_NoTwoCategoriesShareAGlyph()
    {
        var glyphs = Enum.GetValues<RequestCategory>()
            .Select(NewRequestCategoryGlyphs.For)
            .ToList();

        Assert.AreEqual(glyphs.Count, glyphs.Distinct(StringComparer.Ordinal).Count());
    }
}
