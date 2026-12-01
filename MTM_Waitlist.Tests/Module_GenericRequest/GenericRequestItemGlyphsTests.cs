using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.GenericRequest.Models;

namespace MTM_Waitlist.Tests.Module_GenericRequest;

/// <summary>
/// The glyph an item card draws is a scan aid: tooling, waste and goods each draw their own, and a code the mapping
/// does not know draws the goods glyph rather than nothing.
/// </summary>
[TestClass]
public sealed class GenericRequestItemGlyphsTests
{
    [TestMethod]
    public void Unit_GenericRequestItemGlyphsTests_ADieDrawsToolingAndScrapDrawsWaste()
    {
        Assert.AreEqual(GenericRequestItemGlyphs.Tooling, GenericRequestItemGlyphs.For("pickup-die"));
        Assert.AreEqual(GenericRequestItemGlyphs.Tooling, GenericRequestItemGlyphs.For("deliver-die"));
        Assert.AreEqual(GenericRequestItemGlyphs.Waste, GenericRequestItemGlyphs.For("pickup-scrap"));
    }

    [TestMethod]
    public void Unit_GenericRequestItemGlyphsTests_AnythingElseDrawsTheGoodsGlyph()
    {
        Assert.AreEqual(GenericRequestItemGlyphs.Goods, GenericRequestItemGlyphs.For("pickup-hopper"));
        Assert.AreEqual(GenericRequestItemGlyphs.Goods, GenericRequestItemGlyphs.For("inventoried-goods-visual"));
        Assert.AreEqual(GenericRequestItemGlyphs.Goods, GenericRequestItemGlyphs.For("finished-product-wip"));
        Assert.AreEqual(GenericRequestItemGlyphs.Goods, GenericRequestItemGlyphs.For(string.Empty));
    }

    /// <summary>Only a whole part of the code is the word, so the letters inside another word never match.</summary>
    [TestMethod]
    public void Unit_GenericRequestItemGlyphsTests_TheWordIsMatchedAsAWholePartOfTheCode()
    {
        Assert.AreEqual(GenericRequestItemGlyphs.Goods, GenericRequestItemGlyphs.For("pickup-diesel"));
        Assert.AreEqual(GenericRequestItemGlyphs.Goods, GenericRequestItemGlyphs.For("pickup-scrapbook"));
    }
}
