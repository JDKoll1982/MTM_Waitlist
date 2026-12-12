using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Shared.Helpers;

namespace MTM_Waitlist.Tests.Module_Shared.Helpers;

/// <summary>
/// The glyph an item card draws is a scan aid: tooling, waste and goods each draw their own, and a code the mapping
/// does not know draws the goods glyph rather than nothing.
/// </summary>
[TestClass]
public sealed class ItemGlyphsTests
{
    [TestMethod]
    public void Helper_ItemGlyphsTests_ADieDrawsToolingAndScrapDrawsWaste()
    {
        Assert.AreEqual(ItemGlyphs.Tooling, ItemGlyphs.For("pickup-die"));
        Assert.AreEqual(ItemGlyphs.Tooling, ItemGlyphs.For("deliver-die"));
        Assert.AreEqual(ItemGlyphs.Waste, ItemGlyphs.For("pickup-scrap"));
    }

    [TestMethod]
    public void Helper_ItemGlyphsTests_DunnageDrawsPackingAndOtherDrawsThePencil()
    {
        Assert.AreEqual(ItemGlyphs.Packing, ItemGlyphs.For("pickup-dunnage"));
        Assert.AreEqual(ItemGlyphs.Packing, ItemGlyphs.For("deliver-dunnage"));
        Assert.AreEqual(ItemGlyphs.Written, ItemGlyphs.For("other"));
    }

    [TestMethod]
    public void Helper_ItemGlyphsTests_AnythingElseDrawsTheGoodsGlyph()
    {
        Assert.AreEqual(ItemGlyphs.Goods, ItemGlyphs.For("pickup-hopper"));
        Assert.AreEqual(ItemGlyphs.Goods, ItemGlyphs.For("inventoried-goods-visual"));
        Assert.AreEqual(ItemGlyphs.Goods, ItemGlyphs.For("finished-product-wip"));
        Assert.AreEqual(ItemGlyphs.Goods, ItemGlyphs.For(string.Empty));
        Assert.AreEqual(ItemGlyphs.Goods, ItemGlyphs.For(null));
    }

    /// <summary>Only a whole part of the code is the word, so the letters inside another word never match.</summary>
    [TestMethod]
    public void Helper_ItemGlyphsTests_TheWordIsMatchedAsAWholePartOfTheCode()
    {
        Assert.AreEqual(ItemGlyphs.Goods, ItemGlyphs.For("pickup-diesel"));
        Assert.AreEqual(ItemGlyphs.Goods, ItemGlyphs.For("pickup-scrapbook"));
    }
}
