using System.Xml.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Tests.Module_Mock;

namespace MTM_Waitlist.Tests.Module_GenericRequest.Views;

/// <summary>
/// The item step's cards carry the item's name and nothing else, and its one finished-product card is the way to the
/// page that asks which kind of finished product the request is for.
/// </summary>
/// <remarks>
/// Read as markup rather than by activating the page, because the suite runs headless. The bindings are the contract:
/// a card that drew the item's catalogue code beside its name would put a code in front of the person again, and a
/// click on the finished-product card that the page did not handle would leave that card with no way forward.
/// </remarks>
[TestClass]
public sealed class GenericRequestItemPageMarkupTests
{
    private const string ItemPagePath = @"MTM_Waitlist.GenericRequest\Views\GenericRequestItemPage.xaml";

    private const string ItemCodeBehindPath = @"MTM_Waitlist.GenericRequest\Views\GenericRequestItemPage.xaml.cs";

    private const string ProductPickupPagePath = @"MTM_Waitlist.GenericRequest\Views\GenericRequestProductPickupPage.xaml";

    [TestMethod]
    public void UI_GenericRequestItemPageMarkupTests_TheCards_NameTheItemAndDrawNoSecondLine()
    {
        var document = XDocument.Load(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemPagePath));
        var drawn = document
            .Descendants()
            .Where(element => element.Name.LocalName == "TextBlock")
            .Select(element => (string?)element.Attribute("Text") ?? string.Empty)
            .ToList();

        CollectionAssert.Contains(drawn, "{x:Bind Name}", "the card still names the item");
        Assert.IsFalse(
            drawn.Any(text => text.Contains("{x:Bind Code}", StringComparison.Ordinal)),
            "the smaller line under the name is gone: a person choosing an item is not reading catalogue codes");
    }

    [TestMethod]
    public void UI_GenericRequestItemPageMarkupTests_AClickOnTheFinishedProductCard_ReachesTheChosenPage()
    {
        var markup = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemPagePath));

        StringAssert.Contains(markup, @"IsItemClickEnabled=""True""", "a click is how the one card opens its page");
        StringAssert.Contains(
            markup,
            @"ItemClick=""ItemGridView_ItemClick""",
            "the click is handled, or the finished-product card has no way forward");

        var codeBehind = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemCodeBehindPath));

        StringAssert.Contains(
            codeBehind,
            "ViewModel.OpenFinishedProductChooserFor(",
            "the click reaches the view model, which is where the card's kind is read");

        var viewModel = File.ReadAllText(Path.Combine(
            RepositoryPatternScan.FindRepositoryRoot(),
            @"MTM_Waitlist.GenericRequest\ViewModels\GenericRequestItemViewModel.cs"));

        StringAssert.Contains(viewModel, "IsFinishedProductGroup", "only the finished-product card opens a page");
        StringAssert.Contains(viewModel, "OpenFinishedProductChooser();", "the click reaches the chooser");
    }

    [TestMethod]
    public void UI_GenericRequestItemPageMarkupTests_TheFinishedProductPage_AsksTheKindAndBindsItsAnswer()
    {
        var path = Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ProductPickupPagePath);

        Assert.IsTrue(File.Exists(path), "the page the one card opens must exist.");

        var markup = File.ReadAllText(path);

        StringAssert.Contains(markup, "GenericRequestStepFrame", "the page is drawn by the same frame every step uses");
        StringAssert.Contains(markup, "{x:Bind ViewModel.Options}", "it lists the kinds to choose from");
        StringAssert.Contains(
            markup,
            @"{x:Bind ViewModel.Selected, Mode=TwoWay}",
            "the kind chosen is the page's answer");
        StringAssert.Contains(markup, "{x:Bind ViewModel.ContinueCommand}", "answering the page is how the flow moves on");
        StringAssert.Contains(markup, "{x:Bind ViewModel.BackCommand}", "and Back returns to the item step");
    }

    [TestMethod]
    public void UI_GenericRequestItemPageMarkupTests_TheCards_SizeThemselvesLikeTheCategoryGrid()
    {
        var markup = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemPagePath));

        StringAssert.Contains(
            markup,
            "shared:CardGridSizing.MinimumCardWidth",
            "the cards fill the container they are given instead of clustering in one corner");
        StringAssert.Contains(markup, "<ItemsWrapGrid", "the cards wrap rather than forming one column");
        StringAssert.Contains(markup, @"MaximumColumns=""3""", "a tile stays wide enough to read at a glance");
    }

    [TestMethod]
    public void UI_GenericRequestItemPageMarkupTests_ADoubleTapOnACard_ReachesTheShortcutOnThePageCodeBehind()
    {
        var markup = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemPagePath));

        StringAssert.Contains(
            markup,
            @"DoubleTapped=""ItemGridView_DoubleTapped""",
            "a double tap on a card is handled, or the shortcut does nothing");

        var codeBehind = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemCodeBehindPath));

        StringAssert.Contains(
            codeBehind,
            "ViewModel.AdvanceFromDoubleTap(",
            "the shortcut reaches the view model, which decides whether the step may move on");
    }

    /// <summary>
    /// Every card draws its glyph on the title's row, and the block beneath the title is drawn only when the card has a
    /// subtitle or a badge — which is what keeps a card that names an item alone level with one that names a system too.
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestItemPageMarkupTests_EveryCard_PutsItsGlyphOnTheTitleRowAndCollapsesAnEmptySubtitle()
    {
        var document = XDocument.Load(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemPagePath));
        var elements = document.Descendants().ToList();

        var glyph = elements.Single(element =>
            element.Name.LocalName == "FontIcon"
            && ((string?)element.Attribute("Glyph"))?.Contains("IconGlyph", StringComparison.Ordinal) == true);
        var title = elements.Single(element =>
            element.Name.LocalName == "TextBlock"
            && (string?)element.Attribute("Text") == "{x:Bind Name}");

        Assert.AreEqual("0", (string?)title.Attribute("Grid.Row"), "the name sits on the card's first row");
        Assert.AreEqual(
            "0",
            (string?)glyph.Parent?.Attribute("Grid.Row"),
            "the glyph sits on the same row as the name rather than in the card's corner");
        Assert.AreEqual(
            "Center",
            (string?)glyph.Parent?.Attribute("VerticalAlignment"),
            "and centres on that row");

        var subtitle = elements.Single(element =>
            element.Name.LocalName == "TextBlock"
            && (string?)element.Attribute("Text") == "{x:Bind CardCaption}");

        StringAssert.Contains(
            (string?)subtitle.Parent?.Attribute("Visibility") ?? string.Empty,
            "{x:Bind HasCardMetadata",
            "the subtitle and badge block collapses when a card has neither, so the name centres in the card");
    }
}
