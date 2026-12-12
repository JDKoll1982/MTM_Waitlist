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

    /// <summary>
    /// The finished-product cards are gone: the inventoried-goods card is the only card that names no item, so no card
    /// on this step opens a page of its own — and the one click this grid handles is the one that chooses a card and
    /// advances, not a card that navigates somewhere of its own.
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestItemPageMarkupTests_NoCardOpensAChooserOfItsOwn()
    {
        var markup = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemPagePath));

        // One click surface on this page: the grid's own. A second click handler is what a card that navigates
        // somewhere of its own would need, so counting them is what keeps that from creeping back in unnoticed.
        var clicks = markup.Split("ItemClick=", StringSplitOptions.None).Length - 1;
        Assert.AreEqual(
            1,
            clicks,
            "the grid handles exactly one click - the one that chooses a card and advances - and no card has a click "
            + "that goes somewhere else");

        var viewModel = File.ReadAllText(Path.Combine(
            RepositoryPatternScan.FindRepositoryRoot(),
            @"MTM_Waitlist.GenericRequest\ViewModels\GenericRequestItemViewModel.cs"));

        Assert.IsFalse(
            viewModel.Contains("FinishedProduct", StringComparison.Ordinal),
            "the step no longer folds four product pickups into a card of their own");
        Assert.IsFalse(
            File.Exists(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ProductPickupPagePath)),
            "and the page behind that card is gone with it");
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
    public void UI_GenericRequestItemPageMarkupTests_TheStep_DrawsNoContinueButtonAndNoChosenState()
    {
        var markup = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemPagePath));

        StringAssert.Contains(
            markup,
            @"ContinueVisible=""{x:Bind ViewModel.ShowsContinue, Mode=OneWay}""",
            "the card is the way on, so the Continue button appears only beside a card's question, never beside the cards");
        Assert.IsFalse(
            markup.Contains("IsSelected", StringComparison.Ordinal),
            "no card draws a chosen state: the click either leaves or reveals the question");
        StringAssert.Contains(
            markup,
            @"SelectionMode=""None""",
            "the grid keeps no selection of its own either");
    }

    [TestMethod]
    public void UI_GenericRequestItemPageMarkupTests_AClickOnACard_ReachesTheChoiceAndTheWayOnThePageCodeBehind()
    {
        var markup = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemPagePath));

        StringAssert.Contains(
            markup,
            @"ItemClick=""ItemGridView_ItemClick""",
            "a click on a card is handled, or choosing an item takes a click plus a second one");
        StringAssert.Contains(
            markup,
            @"IsItemClickEnabled=""True""",
            "the grid must report the click, or the handler never runs");

        var codeBehind = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemCodeBehindPath));

        StringAssert.Contains(
            codeBehind,
            "ViewModel.SelectFromItem(",
            "the click reaches the view model, which decides whether the step may move on");
    }

    /// <summary>
    /// Enter in the answer box is the answer. The Other item is a description and nothing else, so submitting it leaves
    /// for the review step rather than making the requester reach for the button (owner direction, 2026-12-11).
    /// </summary>
    [TestMethod]
    public void UI_GenericRequestItemPageMarkupTests_TheAnswerBox_TakesEnterAsTheAnswer()
    {
        var markup = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemPagePath));
        var codeBehind = File.ReadAllText(Path.Combine(RepositoryPatternScan.FindRepositoryRoot(), ItemCodeBehindPath));

        StringAssert.Contains(markup, @"KeyDown=""OnAnswerKeyDown""", "the answer box decides Enter for itself");
        StringAssert.Contains(
            markup,
            @"SelectedItem=""{x:Bind ViewModel.SelectedOption, Mode=TwoWay}""",
            "the option list states its own choice, which the answer then follows");
        Assert.IsFalse(
            markup.Contains(@"SelectedItem=""{x:Bind ViewModel.Answer", StringComparison.Ordinal),
            "the list must not share the box's answer: an empty list reports a null selection and would delete what "
            + "was just typed");
        StringAssert.Contains(
            codeBehind,
            "private void OnAnswerKeyDown",
            "and the page carries the handler the markup names, or the key does nothing");
        StringAssert.Contains(
            codeBehind,
            "ContinueCommand.CanExecute(null)",
            "Enter leaves only when the answer is one the step may leave with");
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
